using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace SpaceSaver.Converters;

// Inverts a bool. Useful for enabling controls when something is NOT running.
public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c) => value is bool b && !b;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => value is bool b && !b;
}

// bool -> Visibility (true => Visible). Pass "Invert" to flip.
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        bool b = value is bool x && x;
        if (p as string == "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c)
        => value is Visibility v && v == Visibility.Visible;
}

// Visible when the bound value is non-null / non-empty string.
public sealed class NotNullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        bool has = value is string s ? !string.IsNullOrWhiteSpace(s) : value is not null;
        if (p as string == "Invert") has = !has;
        return has ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

// Visible when an int count is > 0. Pass "Invert" for the empty case.
public sealed class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        bool any = value is int i && i > 0;
        if (p as string == "Invert") any = !any;
        return any ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

// Multiplies a 0..1 fraction by the bound pixel width (passed as parameter from
// an ancestor's ActualWidth) to size a usage bar. Used with a fraction value.
public sealed class FractionToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type t, object? p, CultureInfo c)
    {
        if (values.Length == 2 && values[0] is double frac && values[1] is double width && width > 0)
            return Math.Max(0, Math.Min(1, frac)) * width;
        return 0d;
    }
    public object[] ConvertBack(object value, Type[] t, object? p, CultureInfo c)
        => throw new NotSupportedException();
}

// Highlights cautioned cache categories with an amber accent.
public sealed class CautionToBrushConverter : IValueConverter
{
    private static readonly Brush Caution = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
    private static readonly Brush Normal = new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF));
    public object Convert(object value, Type t, object? p, CultureInfo c)
        => value is bool b && b ? Caution : Normal;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

// Converts a hex color string ("#RRGGBB") to a Brush.
public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString((string)value)); }
        catch { return Brushes.Gray; }
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}
