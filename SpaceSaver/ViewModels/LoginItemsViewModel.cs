using System.Collections.ObjectModel;
using System.ComponentModel;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Lists and toggles Windows startup programs (registry Run keys + Startup
// folders). The Windows equivalent of the macOS Login Items manager.
public sealed class LoginItemsViewModel : ObservableObject
{
    public ObservableCollection<LoginItem> Items { get; } = new();

    private bool _isLoading;
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public bool HasItems => Items.Count > 0;
    public int EnabledCount => Items.Count(i => i.IsEnabled);

    public AsyncRelayCommand RefreshCommand { get; }

    public LoginItemsViewModel()
    {
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsLoading);
    }

    public async Task LoadAsync()
    {
        var cached = ScanCache.Shared.Get<List<LoginItem>>(ScanCache.Keys.LoginItems);
        if (cached is not null) { Replace(cached); return; }
        await PerformLoadAsync();
    }

    private async Task PerformLoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        var items = await Task.Run(StartupItems.Load);
        ScanCache.Shared.Set(ScanCache.Keys.LoginItems, items, ScanCache.Ttl.Medium);
        Replace(items);
        IsLoading = false;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.LoginItems);
        await PerformLoadAsync();
    }

    // Called when a toggle switch flips. Applies the change to the OS and
    // reverts the UI if it failed (e.g. an all-users entry needing admin).
    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LoginItem.IsEnabled) || sender is not LoginItem item) return;

        bool ok = StartupItems.Toggle(item, item.IsEnabled);
        if (!ok)
        {
            ErrorMessage = $"Could not change \"{item.Name}\". All-users startup entries require running as administrator.";
            // Revert without re-triggering OS work.
            item.PropertyChanged -= OnItemChanged;
            item.IsEnabled = !item.IsEnabled;
            item.PropertyChanged += OnItemChanged;
        }
        else
        {
            ErrorMessage = null;
            ScanCache.Shared.Set(ScanCache.Keys.LoginItems, Items.ToList(), ScanCache.Ttl.Medium);
        }
        OnPropertyChanged(nameof(EnabledCount));
    }

    private void Replace(IEnumerable<LoginItem> items)
    {
        foreach (var i in Items) i.PropertyChanged -= OnItemChanged;
        Items.Clear();
        foreach (var i in items) { i.PropertyChanged += OnItemChanged; Items.Add(i); }
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(EnabledCount));
    }
}
