using SpaceSaver.Utilities;

namespace SpaceSaver.ViewModels;

// Shows Recycle Bin size/count and empties it. The Windows equivalent of the
// macOS Trash Manager.
public sealed class TrashViewModel : ObservableObject
{
    private long _size;
    public long Size { get => _size; private set { if (SetProperty(ref _size, value)) OnPropertyChanged(nameof(FormattedSize)); } }

    private int _itemCount;
    public int ItemCount { get => _itemCount; private set { if (SetProperty(ref _itemCount, value)) OnPropertyChanged(nameof(IsEmpty)); } }

    private bool _isLoading;
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }

    private bool _isEmptying;
    public bool IsEmptying { get => _isEmptying; private set => SetProperty(ref _isEmptying, value); }

    public bool IsEmpty => Size == 0 && ItemCount == 0;
    public string FormattedSize => FileSizeFormatter.String(Size);

    // 0..1 fill of the gauge, scaled so anything over ~10 GB reads as "full".
    public double FillFraction => Math.Min(1.0, Size / 10_000_000_000.0);

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand EmptyCommand { get; }
    public RelayCommand OpenCommand { get; }

    public TrashViewModel()
    {
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsLoading);
        EmptyCommand = new AsyncRelayCommand(EmptyAsync, () => !IsEmpty && !IsEmptying);
        OpenCommand = new RelayCommand(Shell.OpenRecycleBin);
    }

    public async Task RefreshAsync()
    {
        IsLoading = true;
        var (size, count) = await Task.Run(Shell.QueryRecycleBin);
        Size = size;
        ItemCount = (int)count;
        OnPropertyChanged(nameof(FillFraction));
        IsLoading = false;
    }

    private async Task EmptyAsync()
    {
        IsEmptying = true;
        await Task.Run(Shell.EmptyRecycleBin);
        IsEmptying = false;
        await RefreshAsync();
    }
}
