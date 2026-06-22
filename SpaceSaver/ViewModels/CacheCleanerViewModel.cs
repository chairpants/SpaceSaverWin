using System.Collections.ObjectModel;
using System.ComponentModel;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Measures Windows cache categories and recycles the selected ones.
public sealed class CacheCleanerViewModel : ObservableObject
{
    private readonly CacheLocator _locator = CacheLocator.Shared;

    public ObservableCollection<CacheCategory> Categories { get; } = new();

    private bool _isScanning;
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }

    private bool _isCleaning;
    public bool IsCleaning { get => _isCleaning; private set => SetProperty(ref _isCleaning, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    private long _totalFreed;
    public long TotalFreed { get => _totalFreed; private set { if (SetProperty(ref _totalFreed, value)) OnPropertyChanged(nameof(FormattedTotalFreed)); } }
    public string FormattedTotalFreed => FileSizeFormatter.String(TotalFreed);

    public long SelectedSize => Categories.Where(c => c.IsSelected).Sum(c => c.CalculatedSize);
    public long TotalSize => Categories.Sum(c => c.CalculatedSize);
    public string FormattedSelectedSize => FileSizeFormatter.String(SelectedSize);
    public string FormattedTotalSize => FileSizeFormatter.String(TotalSize);
    public int SelectedCount => Categories.Count(c => c.IsSelected);
    public bool HasCategories => Categories.Count > 0;

    // Drill-down ("More Info") state.
    private CacheCategory? _detailCategory;
    public CacheCategory? DetailCategory { get => _detailCategory; private set => SetProperty(ref _detailCategory, value); }
    public ObservableCollection<CacheBreakdownItem> Breakdown { get; } = new();
    private bool _isLoadingBreakdown;
    public bool IsLoadingBreakdown { get => _isLoadingBreakdown; private set => SetProperty(ref _isLoadingBreakdown, value); }

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand DeselectAllCommand { get; }
    public AsyncRelayCommand CleanCommand { get; }
    public RelayCommand<CacheCategory> MoreInfoCommand { get; }
    public RelayCommand CloseDetailCommand { get; }

    public CacheCleanerViewModel()
    {
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsScanning);
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => HasCategories);
        DeselectAllCommand = new RelayCommand(() => SetAll(false), () => HasCategories);
        CleanCommand = new AsyncRelayCommand(CleanSelectedAsync, () => SelectedCount > 0 && !IsCleaning);
        MoreInfoCommand = new RelayCommand<CacheCategory>(c => { if (c is not null) _ = LoadBreakdownAsync(c); });
        CloseDetailCommand = new RelayCommand(() => { DetailCategory = null; Breakdown.Clear(); });
    }

    public async Task ScanAsync()
    {
        var cached = ScanCache.Shared.Get<List<CacheCategory>>(ScanCache.Keys.CacheCleaner);
        if (cached is not null) { Replace(cached); return; }
        await PerformScanAsync();
    }

    private async Task PerformScanAsync()
    {
        IsScanning = true;
        ErrorMessage = null;
        var measured = await _locator.MeasureAllAsync();
        var list = measured.ToList();
        ScanCache.Shared.Set(ScanCache.Keys.CacheCleaner, list, ScanCache.Ttl.Short);
        Replace(list);
        IsScanning = false;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.CacheCleaner);
        await PerformScanAsync();
    }

    private async Task CleanSelectedAsync()
    {
        IsCleaning = true;
        long freed = 0;
        foreach (var c in Categories.Where(c => c.IsSelected).ToList())
        {
            try { freed += await _locator.CleanCategoryAsync(c); }
            catch (Exception ex) { ErrorMessage = $"Error cleaning {c.Name}: {ex.Message}"; }
        }
        TotalFreed += freed;
        IsCleaning = false;
        await ForceRefreshAsync();
    }

    public async Task LoadBreakdownAsync(CacheCategory category)
    {
        DetailCategory = category;
        Breakdown.Clear();
        IsLoadingBreakdown = true;
        foreach (var path in category.Paths)
        {
            var items = await _locator.GetBreakdownAsync(path);
            foreach (var i in items) Breakdown.Add(i);
        }
        IsLoadingBreakdown = false;
    }

    private void SetAll(bool selected) { foreach (var c in Categories) c.IsSelected = selected; }

    private void Replace(IEnumerable<CacheCategory> items)
    {
        foreach (var c in Categories) c.PropertyChanged -= OnItemChanged;
        Categories.Clear();
        foreach (var c in items) { c.PropertyChanged += OnItemChanged; Categories.Add(c); }
        RaiseAggregates();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CacheCategory.IsSelected) or nameof(CacheCategory.CalculatedSize))
            RaiseAggregates();
    }

    private void RaiseAggregates()
    {
        OnPropertyChanged(nameof(SelectedSize));
        OnPropertyChanged(nameof(TotalSize));
        OnPropertyChanged(nameof(FormattedSelectedSize));
        OnPropertyChanged(nameof(FormattedTotalSize));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasCategories));
    }
}
