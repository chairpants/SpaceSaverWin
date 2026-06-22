using System.Collections.ObjectModel;
using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// A single entry in the sidebar.
public sealed class NavItem
{
    public required string Title { get; init; }
    public required string Glyph { get; init; }     // Segoe MDL2 Assets glyph
    public required object ViewModel { get; init; }
    public required Func<Task>? OnSelected { get; init; }
}

// Top-level shell: owns every feature view model and drives sidebar navigation.
public sealed class MainViewModel : ObservableObject
{
    public DashboardViewModel Dashboard { get; } = new();
    public LargeFilesViewModel LargeFiles { get; } = new();
    public DuplicateViewModel Duplicates { get; } = new();
    public CacheCleanerViewModel CacheCleaner { get; } = new();
    public TrashViewModel Trash { get; } = new();
    public DownloadsViewModel Downloads { get; } = new();
    public AppUninstallerViewModel Uninstaller { get; } = new();
    public LoginItemsViewModel StartupItems { get; } = new();

    public ObservableCollection<NavItem> NavItems { get; }

    private NavItem? _selected;
    public NavItem? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value) && value?.OnSelected is { } load)
                _ = load();
        }
    }

    public MainViewModel()
    {
        NavItems = new ObservableCollection<NavItem>
        {
            new() { Title = "Dashboard",       Glyph = "", ViewModel = Dashboard,    OnSelected = Dashboard.LoadAsync },
            new() { Title = "Large Files",     Glyph = "", ViewModel = LargeFiles,   OnSelected = LargeFiles.ScanAsync },
            new() { Title = "Duplicate Finder",Glyph = "", ViewModel = Duplicates,   OnSelected = Duplicates.ScanAsync },
            new() { Title = "Cache Cleaner",   Glyph = "", ViewModel = CacheCleaner, OnSelected = CacheCleaner.ScanAsync },
            new() { Title = "Downloads",       Glyph = "", ViewModel = Downloads,    OnSelected = Downloads.ScanAsync },
            new() { Title = "Recycle Bin",     Glyph = "", ViewModel = Trash,        OnSelected = Trash.RefreshAsync },
            new() { Title = "Uninstall Apps",  Glyph = "", ViewModel = Uninstaller,  OnSelected = Uninstaller.ScanAsync },
            new() { Title = "Startup Items",   Glyph = "", ViewModel = StartupItems, OnSelected = StartupItems.LoadAsync },
        };

        Selected = NavItems[0];
    }
}
