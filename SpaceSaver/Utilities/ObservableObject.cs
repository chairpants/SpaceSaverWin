using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SpaceSaver.Utilities;

// Base class providing INotifyPropertyChanged, the WPF equivalent of
// SwiftUI's ObservableObject + @Published. Setting a property via SetProperty
// raises PropertyChanged so bound UI refreshes automatically.
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}
