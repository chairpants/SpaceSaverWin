using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Data;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Lists installed programs and launches their uninstaller. On Windows we run
// the program's registered UninstallString (we can't silently delete an app
// the way macOS can trash an .app bundle), then optionally recycle leftover
// AppData folders.
public sealed class AppUninstallerViewModel : ObservableObject
{
    public ObservableCollection<AppInfo> Apps { get; } = new();
    private readonly ICollectionView _view;
    public ICollectionView AppsView => _view;

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _view.Refresh(); }
    }

    private bool _isScanning;
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    private AppInfo? _selectedApp;
    public AppInfo? SelectedApp
    {
        get => _selectedApp;
        set
        {
            if (SetProperty(ref _selectedApp, value))
            {
                Leftovers.Clear();
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public ObservableCollection<string> Leftovers { get; } = new();
    public bool HasSelection => SelectedApp is not null;
    public bool HasApps => Apps.Count > 0;
    public int AppCount => Apps.Count;

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand UninstallCommand { get; }
    public AsyncRelayCommand FindLeftoversCommand { get; }
    public RelayCommand RecycleLeftoversCommand { get; }
    public RelayCommand RevealCommand { get; }

    public AppUninstallerViewModel()
    {
        _view = CollectionViewSource.GetDefaultView(Apps);
        _view.Filter = o => o is AppInfo a &&
            (string.IsNullOrWhiteSpace(SearchText) ||
             a.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsScanning);
        UninstallCommand = new RelayCommand(Uninstall, () => HasSelection);
        FindLeftoversCommand = new AsyncRelayCommand(FindLeftoversAsync, () => HasSelection);
        RecycleLeftoversCommand = new RelayCommand(RecycleLeftovers, () => Leftovers.Count > 0);
        RevealCommand = new RelayCommand(Reveal, () => HasSelection && SelectedApp?.InstallLocation is not null);
    }

    public async Task ScanAsync()
    {
        var cached = ScanCache.Shared.Get<List<AppInfo>>(ScanCache.Keys.Apps);
        if (cached is not null) { Replace(cached); return; }
        await PerformScanAsync();
    }

    private async Task PerformScanAsync()
    {
        IsScanning = true;
        ErrorMessage = null;

        // Desktop (registry) apps and Store/Xbox (Appx) apps in parallel.
        var desktopTask = AppRegistry.ScanAsync();
        var storeTask = AppxPackages.ScanAsync();
        await Task.WhenAll(desktopTask, storeTask);

        var apps = new List<AppInfo>(desktopTask.Result);
        apps.AddRange(storeTask.Result);
        apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

        ScanCache.Shared.Set(ScanCache.Keys.Apps, apps, ScanCache.Ttl.Long);
        Replace(apps);
        IsScanning = false;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.Apps);
        await PerformScanAsync();
    }

    // Removes the selected app. Store/Xbox apps are removed silently via
    // Remove-AppxPackage; desktop apps launch their own uninstaller UI.
    private async void Uninstall()
    {
        var app = SelectedApp;
        if (app is null) return;

        if (app.Kind == AppKind.Store)
        {
            ErrorMessage = null;
            var (ok, message) = await Task.Run(() => AppxPackages.Uninstall(app));
            if (ok)
            {
                Apps.Remove(app);
                SelectedApp = null;
                OnPropertyChanged(nameof(HasApps));
                OnPropertyChanged(nameof(AppCount));
                ScanCache.Shared.Set(ScanCache.Keys.Apps, Apps.ToList(), ScanCache.Ttl.Long);
            }
            else
            {
                ErrorMessage = $"Could not remove {app.Name}: {message}";
            }
            return;
        }

        if (app.UninstallCommand is not { } cmd) return;
        try
        {
            var (file, args) = SplitCommand(cmd);
            Process.Start(new ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Could not start uninstaller for {app.Name}: {ex.Message}";
        }
    }

    private async Task FindLeftoversAsync()
    {
        var app = SelectedApp;
        if (app is null) return;
        Leftovers.Clear();
        var found = await Task.Run(() => AppRegistry.FindLeftovers(app));
        foreach (var f in found) Leftovers.Add(f);
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private void RecycleLeftovers()
    {
        foreach (var path in Leftovers.ToList())
            if (Shell.MoveToRecycleBin(path))
                Leftovers.Remove(path);
    }

    private void Reveal()
    {
        if (SelectedApp?.InstallLocation is { } loc) Shell.OpenFolder(loc);
    }

    // Splits a registry UninstallString into executable + arguments, honoring
    // a leading quoted path.
    private static (string file, string args) SplitCommand(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.StartsWith('"'))
        {
            int end = cmd.IndexOf('"', 1);
            if (end > 0)
                return (cmd[1..end], cmd[(end + 1)..].Trim());
        }
        int space = cmd.IndexOf(' ');
        return space < 0 ? (cmd, "") : (cmd[..space], cmd[(space + 1)..].Trim());
    }

    private void Replace(IEnumerable<AppInfo> apps)
    {
        Apps.Clear();
        foreach (var a in apps) Apps.Add(a);
        SelectedApp = null;
        OnPropertyChanged(nameof(HasApps));
        OnPropertyChanged(nameof(AppCount));
    }
}
