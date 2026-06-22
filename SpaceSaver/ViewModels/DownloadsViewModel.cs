using System.Collections.ObjectModel;
using System.ComponentModel;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Lists everything in the Downloads folder and filters by age or size.
public sealed class DownloadsViewModel : ObservableObject
{
    public enum FilterMode { All, OlderThan, LargerThan }

    public IReadOnlyList<FilterMode> Modes { get; } =
        new[] { FilterMode.All, FilterMode.OlderThan, FilterMode.LargerThan };

    private readonly FileScanner _scanner = new();

    // All scanned files (unfiltered source).
    private readonly List<ScanResult> _all = new();

    // Filtered view bound to the UI.
    public ObservableCollection<ScanResult> Files { get; } = new();

    public IReadOnlyList<int> DayOptions { get; } = new[] { 30, 60, 90, 180, 365 };
    public IReadOnlyList<SizeOption> SizeOptions { get; } = new[]
    {
        new SizeOption { Label = "1 MB",   Bytes = 1_000_000 },
        new SizeOption { Label = "10 MB",  Bytes = 10_000_000 },
        new SizeOption { Label = "100 MB", Bytes = 100_000_000 },
        new SizeOption { Label = "500 MB", Bytes = 500_000_000 },
        new SizeOption { Label = "1 GB",   Bytes = 1_000_000_000 },
    };

    private FilterMode _mode = FilterMode.All;
    public FilterMode Mode { get => _mode; set { if (SetProperty(ref _mode, value)) ApplyFilter(); } }

    private int _filterDays = 30;
    public int FilterDays { get => _filterDays; set { if (SetProperty(ref _filterDays, value)) ApplyFilter(); } }

    private SizeOption _filterSize;
    public SizeOption FilterSize { get => _filterSize; set { if (SetProperty(ref _filterSize, value)) ApplyFilter(); } }

    private bool _isScanning;
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }

    private bool _isDeleting;
    public bool IsDeleting { get => _isDeleting; private set => SetProperty(ref _isDeleting, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public long FilteredTotalSize => Files.Sum(f => f.SizeInBytes);
    public long SelectedSizeBytes => Files.Where(f => f.IsSelected).Sum(f => f.SizeInBytes);
    public int SelectedCount => Files.Count(f => f.IsSelected);
    public string FormattedFilteredTotalSize => FileSizeFormatter.String(FilteredTotalSize);
    public string FormattedSelectedSize => FileSizeFormatter.String(SelectedSizeBytes);
    public bool HasFiles => Files.Count > 0;

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand DeselectAllCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public RelayCommand<ScanResult> RevealCommand { get; }

    public DownloadsViewModel()
    {
        _filterSize = SizeOptions[1];
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsScanning);
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => HasFiles);
        DeselectAllCommand = new RelayCommand(() => SetAll(false), () => HasFiles);
        DeleteCommand = new AsyncRelayCommand(DeleteSelectedAsync, () => SelectedCount > 0 && !IsDeleting);
        RevealCommand = new RelayCommand<ScanResult>(r => { if (r is not null) Reveal(r); });
        Files.CollectionChanged += (_, _) => RaiseAggregates();
    }

    public async Task ScanAsync()
    {
        var cached = ScanCache.Shared.Get<List<ScanResult>>(ScanCache.Keys.Downloads);
        if (cached is not null) { LoadSource(cached); return; }
        await PerformScanAsync();
    }

    private async Task PerformScanAsync()
    {
        IsScanning = true;
        ErrorMessage = null;
        var results = await _scanner.ScanDownloadsAsync();
        ScanCache.Shared.Set(ScanCache.Keys.Downloads, results, ScanCache.Ttl.Medium);
        LoadSource(results);
        IsScanning = false;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.Downloads);
        await PerformScanAsync();
    }

    private void LoadSource(IEnumerable<ScanResult> items)
    {
        foreach (var r in _all) r.PropertyChanged -= OnItemChanged;
        _all.Clear();
        _all.AddRange(items);
        foreach (var r in _all) r.PropertyChanged += OnItemChanged;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        IEnumerable<ScanResult> view = _all;
        switch (Mode)
        {
            case FilterMode.OlderThan:
                view = _all.Where(f => f.DaysSinceLastAccess is { } d && d >= FilterDays);
                break;
            case FilterMode.LargerThan:
                view = _all.Where(f => f.SizeInBytes >= FilterSize.Bytes);
                break;
        }

        Files.Clear();
        foreach (var f in view) Files.Add(f);
        RaiseAggregates();
    }

    private async Task DeleteSelectedAsync()
    {
        IsDeleting = true;
        var toDelete = Files.Where(f => f.IsSelected).ToList();
        await Task.Run(() =>
        {
            foreach (var f in toDelete)
                if (!Shell.MoveToRecycleBin(f.Path))
                    ErrorMessage = $"Could not recycle {f.FileName}.";
        });

        foreach (var f in toDelete) { _all.Remove(f); f.PropertyChanged -= OnItemChanged; }
        ApplyFilter();
        ScanCache.Shared.Set(ScanCache.Keys.Downloads, _all.ToList(), ScanCache.Ttl.Medium);
        IsDeleting = false;
    }

    public void Reveal(ScanResult r) => Shell.RevealInExplorer(r.Path);

    private void SetAll(bool selected) { foreach (var f in Files) f.IsSelected = selected; }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScanResult.IsSelected)) RaiseAggregates();
    }

    private void RaiseAggregates()
    {
        OnPropertyChanged(nameof(FilteredTotalSize));
        OnPropertyChanged(nameof(SelectedSizeBytes));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(FormattedFilteredTotalSize));
        OnPropertyChanged(nameof(FormattedSelectedSize));
        OnPropertyChanged(nameof(HasFiles));
    }
}
