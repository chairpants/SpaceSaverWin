using System.Collections.ObjectModel;
using SpaceSaver.Models;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Loads disk info and a category breakdown for the dashboard.
public sealed class DashboardViewModel : ObservableObject
{
    private readonly DiskUsage _diskUsage = DiskUsage.Shared;

    public ObservableCollection<DiskCategory> Categories { get; } = new();
    public ObservableCollection<DiskInfo> Drives { get; } = new();

    private DiskInfo? _diskInfo;
    public DiskInfo? DiskInfo
    {
        get => _diskInfo;
        private set
        {
            if (SetProperty(ref _diskInfo, value))
            {
                OnPropertyChanged(nameof(UsedPercentageText));
                OnPropertyChanged(nameof(HasData));
            }
        }
    }

    // Drive the gauge/stats reflect. Selecting another drive updates the
    // displayed capacity. Defaults to the system drive.
    private DiskInfo? _selectedDrive;
    public DiskInfo? SelectedDrive
    {
        get => _selectedDrive;
        set { if (SetProperty(ref _selectedDrive, value) && value is not null) DiskInfo = value; }
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool HasData => DiskInfo is not null;
    public string UsedPercentageText => DiskInfo is { } d ? $"{d.UsedPercentage * 100:0}%" : "—";

    public AsyncRelayCommand RefreshCommand { get; }

    public DashboardViewModel()
    {
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
    }

    public async Task LoadAsync()
    {
        IsLoading = true;

        // Disk info is a fast system call.
        var system = _diskUsage.GetSystemDriveInfo();

        Drives.Clear();
        foreach (var drive in _diskUsage.GetAllDrives())
            Drives.Add(drive);

        // Select the system drive by matching its path within the fresh list.
        SelectedDrive = Drives.FirstOrDefault(d => d.VolumePath == system.VolumePath) ?? system;

        // Category breakdown scans directories — slower, runs in background.
        var categories = await _diskUsage.GetCategoryBreakdownAsync();
        Categories.Clear();
        foreach (var c in categories)
            Categories.Add(c);

        IsLoading = false;
    }
}
