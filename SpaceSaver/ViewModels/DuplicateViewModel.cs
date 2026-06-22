using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Finds duplicate files (size + SHA-256) and lets the user recycle extras.
public sealed class DuplicateViewModel : ObservableObject
{
    private readonly FileScanner _scanner = new();

    public ObservableCollection<DuplicateGroup> Groups { get; } = new();

    // Selectable scan roots: user profile + each drive (plus any browsed folder).
    public ObservableCollection<string> Locations { get; } = new();

    private string _scanDirectory = KnownFolders.UserProfile;
    public string ScanDirectory { get => _scanDirectory; set => SetProperty(ref _scanDirectory, value); }

    private bool _isScanning;
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }

    private double _scanProgress;
    public double ScanProgress { get => _scanProgress; private set => SetProperty(ref _scanProgress, value); }

    private bool _isDeleting;
    public bool IsDeleting { get => _isDeleting; private set => SetProperty(ref _isDeleting, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public long TotalWastedSpace => Groups.Sum(g => g.WastedSpace);
    public string FormattedWastedSpace => FileSizeFormatter.String(TotalWastedSpace);
    public int GroupCount => Groups.Count;
    public int TotalDuplicateFiles => Groups.Sum(g => g.Files.Count);
    public int SelectedCount => Groups.Sum(g => g.Files.Count(f => f.IsSelected));
    public bool HasGroups => Groups.Count > 0;

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand BrowseCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public RelayCommand AutoSelectCommand { get; }

    public DuplicateViewModel()
    {
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsScanning);
        BrowseCommand = new RelayCommand(Browse);
        AutoSelectCommand = new RelayCommand(AutoSelect, () => HasGroups);
        DeleteCommand = new AsyncRelayCommand(DeleteSelectedAsync, () => SelectedCount > 0 && !IsDeleting);

        Locations.Add(KnownFolders.UserProfile);
        foreach (var d in DiskUsage.Shared.GetAllDrives())
            Locations.Add(d.VolumePath);
    }

    public async Task ScanAsync()
    {
        var cached = ScanCache.Shared.Get<List<DuplicateGroup>>(ScanCache.Keys.Duplicates);
        if (cached is not null) { Replace(cached); return; }
        await PerformScanAsync();
    }

    private async Task PerformScanAsync()
    {
        IsScanning = true;
        ErrorMessage = null;
        ScanProgress = 0;
        var progress = new Progress<double>(p => ScanProgress = p);

        var groups = await _scanner.ScanDuplicatesAsync(ScanDirectory, progress);
        ScanCache.Shared.Set(ScanCache.Keys.Duplicates, groups, ScanCache.Ttl.Long);
        Replace(groups);
        IsScanning = false;
        ScanProgress = 1;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.Duplicates);
        await PerformScanAsync();
    }

    private void Browse()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder to scan for duplicates" };
        if (dlg.ShowDialog() == true && Directory.Exists(dlg.FolderName))
        {
            if (!Locations.Contains(dlg.FolderName)) Locations.Add(dlg.FolderName);
            ScanDirectory = dlg.FolderName;
        }
    }

    // Convenience: in every group, keep the first file and select the rest.
    private void AutoSelect()
    {
        foreach (var g in Groups)
            for (int i = 0; i < g.Files.Count; i++)
                g.Files[i].IsSelected = i > 0;
        RaiseAggregates();
    }

    private async Task DeleteSelectedAsync()
    {
        IsDeleting = true;
        var toDelete = Groups.SelectMany(g => g.Files.Where(f => f.IsSelected)).ToList();
        await Task.Run(() =>
        {
            foreach (var f in toDelete)
                if (!Shell.MoveToRecycleBin(f.Path))
                    ErrorMessage = $"Could not recycle {f.FileName}.";
        });

        foreach (var g in Groups.ToList())
        {
            g.Files.RemoveAll(f => f.IsSelected);
            if (g.Files.Count <= 1)
            {
                foreach (var f in g.Files) f.PropertyChanged -= OnItemChanged;
                Groups.Remove(g);
            }
        }

        ScanCache.Shared.Set(ScanCache.Keys.Duplicates, Groups.ToList(), ScanCache.Ttl.Long);
        IsDeleting = false;
        RaiseAggregates();
    }

    private void Replace(IEnumerable<DuplicateGroup> groups)
    {
        foreach (var g in Groups)
            foreach (var f in g.Files) f.PropertyChanged -= OnItemChanged;
        Groups.Clear();
        foreach (var g in groups)
        {
            foreach (var f in g.Files) f.PropertyChanged += OnItemChanged;
            Groups.Add(g);
        }
        RaiseAggregates();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScanResult.IsSelected)) RaiseAggregates();
    }

    private void RaiseAggregates()
    {
        OnPropertyChanged(nameof(TotalWastedSpace));
        OnPropertyChanged(nameof(FormattedWastedSpace));
        OnPropertyChanged(nameof(GroupCount));
        OnPropertyChanged(nameof(TotalDuplicateFiles));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasGroups));
    }
}
