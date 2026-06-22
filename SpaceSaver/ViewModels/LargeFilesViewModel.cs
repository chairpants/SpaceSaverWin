using System.Collections.ObjectModel;
using System.ComponentModel;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

public sealed class SizeOption
{
    public required string Label { get; init; }
    public required long Bytes { get; init; }
    public override string ToString() => Label;
}

// Scans the user profile for large files and lets the user recycle them.
public sealed class LargeFilesViewModel : ObservableObject
{
    private readonly FileScanner _scanner = new();

    public ObservableCollection<ScanResult> Results { get; } = new();

    public IReadOnlyList<SizeOption> SizeOptions { get; } = new[]
    {
        new SizeOption { Label = "50 MB",  Bytes = 50_000_000 },
        new SizeOption { Label = "100 MB", Bytes = 100_000_000 },
        new SizeOption { Label = "250 MB", Bytes = 250_000_000 },
        new SizeOption { Label = "500 MB", Bytes = 500_000_000 },
        new SizeOption { Label = "1 GB",   Bytes = 1_000_000_000 },
    };

    private SizeOption _selectedSize;
    public SizeOption SelectedSize
    {
        get => _selectedSize;
        set => SetProperty(ref _selectedSize, value);
    }

    // Where to scan: the user profile, any fixed/removable drive, or a folder
    // the user browses to. Satisfies "drive select".
    public ObservableCollection<string> Locations { get; } = new();

    private string _selectedLocation = KnownFolders.UserProfile;
    public string SelectedLocation
    {
        get => _selectedLocation;
        set => SetProperty(ref _selectedLocation, value);
    }

    private bool _isScanning;
    public bool IsScanning { get => _isScanning; private set => SetProperty(ref _isScanning, value); }

    private double _scanProgress;
    public double ScanProgress { get => _scanProgress; private set => SetProperty(ref _scanProgress, value); }

    private bool _isDeleting;
    public bool IsDeleting { get => _isDeleting; private set => SetProperty(ref _isDeleting, value); }

    private string? _errorMessage;
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    private string? _cacheAge;
    public string? CacheAge { get => _cacheAge; private set => SetProperty(ref _cacheAge, value); }

    public long TotalSize => Results.Sum(r => r.SizeInBytes);
    public long SelectedSizeBytes => Results.Where(r => r.IsSelected).Sum(r => r.SizeInBytes);
    public int SelectedCount => Results.Count(r => r.IsSelected);
    public string FormattedTotalSize => FileSizeFormatter.String(TotalSize);
    public string FormattedSelectedSize => FileSizeFormatter.String(SelectedSizeBytes);
    public bool HasResults => Results.Count > 0;

    public AsyncRelayCommand ScanCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand DeselectAllCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public RelayCommand BrowseCommand { get; }
    public RelayCommand<ScanResult> RevealCommand { get; }

    public LargeFilesViewModel()
    {
        _selectedSize = SizeOptions[1]; // 100 MB
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        RefreshCommand = new AsyncRelayCommand(ForceRefreshAsync, () => !IsScanning);
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => HasResults);
        DeselectAllCommand = new RelayCommand(() => SetAll(false), () => HasResults);
        DeleteCommand = new AsyncRelayCommand(DeleteSelectedAsync, () => SelectedCount > 0 && !IsDeleting);
        BrowseCommand = new RelayCommand(Browse);
        RevealCommand = new RelayCommand<ScanResult>(r => { if (r is not null) Reveal(r); });
        Results.CollectionChanged += (_, _) => RaiseAggregates();
        BuildLocations();
    }

    private void BuildLocations()
    {
        Locations.Clear();
        Locations.Add(KnownFolders.UserProfile);
        foreach (var d in DiskUsage.Shared.GetAllDrives())
            Locations.Add(d.VolumePath);
        SelectedLocation = KnownFolders.UserProfile;
    }

    private void Browse()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder to scan for large files" };
        if (dlg.ShowDialog() == true && System.IO.Directory.Exists(dlg.FolderName))
        {
            if (!Locations.Contains(dlg.FolderName)) Locations.Add(dlg.FolderName);
            SelectedLocation = dlg.FolderName;
        }
    }

    public async Task ScanAsync()
    {
        var cached = ScanCache.Shared.Get<List<ScanResult>>(ScanCache.Keys.LargeFiles);
        if (cached is not null)
        {
            Replace(cached);
            CacheAge = ScanCache.Shared.AgeDescription(ScanCache.Keys.LargeFiles);
            return;
        }
        await PerformScanAsync();
    }

    private async Task PerformScanAsync()
    {
        IsScanning = true;
        ErrorMessage = null;
        ScanProgress = 0;
        var progress = new Progress<double>(p => ScanProgress = p);

        var results = await _scanner.ScanLargeFilesAsync(
            SelectedLocation, SelectedSize.Bytes, progress);

        Replace(results);
        ScanCache.Shared.Set(ScanCache.Keys.LargeFiles, results, ScanCache.Ttl.Medium);
        CacheAge = null;
        IsScanning = false;
        ScanProgress = 1;
    }

    private async Task ForceRefreshAsync()
    {
        ScanCache.Shared.Invalidate(ScanCache.Keys.LargeFiles);
        await PerformScanAsync();
    }

    private async Task DeleteSelectedAsync()
    {
        IsDeleting = true;
        var toDelete = Results.Where(r => r.IsSelected).ToList();
        await Task.Run(() =>
        {
            foreach (var f in toDelete)
                if (!Shell.MoveToRecycleBin(f.Path))
                    ErrorMessage = $"Could not recycle {f.FileName}.";
        });

        foreach (var f in toDelete) Results.Remove(f);
        ScanCache.Shared.Set(ScanCache.Keys.LargeFiles, Results.ToList(), ScanCache.Ttl.Medium);
        IsDeleting = false;
    }

    public void Reveal(ScanResult r) => Shell.RevealInExplorer(r.Path);

    private void SetAll(bool selected)
    {
        foreach (var r in Results) r.IsSelected = selected;
    }

    private void Replace(IEnumerable<ScanResult> items)
    {
        foreach (var r in Results) r.PropertyChanged -= OnItemChanged;
        Results.Clear();
        foreach (var r in items)
        {
            r.PropertyChanged += OnItemChanged;
            Results.Add(r);
        }
        RaiseAggregates();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScanResult.IsSelected)) RaiseAggregates();
    }

    private void RaiseAggregates()
    {
        OnPropertyChanged(nameof(TotalSize));
        OnPropertyChanged(nameof(SelectedSizeBytes));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(FormattedTotalSize));
        OnPropertyChanged(nameof(FormattedSelectedSize));
        OnPropertyChanged(nameof(HasResults));
    }
}
