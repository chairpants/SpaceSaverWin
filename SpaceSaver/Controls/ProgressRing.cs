using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SpaceSaver.Controls;

// A circular usage gauge: a grey track with an accent arc filled to Fraction
// (0..1) and the percentage drawn in the centre. The WPF analogue of the
// macOS AnimatedProgressRing. Self-contained — draws everything in OnRender.
public sealed class ProgressRing : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty =
        DependencyProperty.Register(nameof(Fraction), typeof(double), typeof(ProgressRing),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty =
        DependencyProperty.Register(nameof(Thickness), typeof(double), typeof(ProgressRing),
            new FrameworkPropertyMetadata(18.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(nameof(TrackBrush), typeof(Brush), typeof(ProgressRing),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x33, 0x38, 0x42)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ArcBrushProperty =
        DependencyProperty.Register(nameof(ArcBrush), typeof(Brush), typeof(ProgressRing),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty =
        DependencyProperty.Register(nameof(Caption), typeof(string), typeof(ProgressRing),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush ArcBrush { get => (Brush)GetValue(ArcBrushProperty); set => SetValue(ArcBrushProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;

        double radius = (size - Thickness) / 2;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        double frac = Math.Max(0, Math.Min(1, Fraction));

        // Track.
        var trackPen = new Pen(TrackBrush, Thickness);
        dc.DrawEllipse(null, trackPen, center, radius, radius);

        // Progress arc, starting at 12 o'clock going clockwise.
        if (frac > 0)
        {
            var arcPen = new Pen(ArcBrush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            double angle = frac * 360.0;
            var start = PointOnCircle(center, radius, 0);
            var end = PointOnCircle(center, radius, angle);

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(start, isFilled: false, isClosed: false);
                ctx.ArcTo(end, new Size(radius, radius), 0,
                    isLargeArc: angle > 180, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, arcPen, geo);
        }

        // Centre percentage + caption.
        var pctText = new FormattedText($"{frac * 100:0}%",
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            size * 0.20, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(pctText, new Point(center.X - pctText.Width / 2, center.Y - pctText.Height / 2 - size * 0.06));

        if (!string.IsNullOrEmpty(Caption))
        {
            var cap = new FormattedText(Caption,
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                size * 0.075, new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF)),
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(cap, new Point(center.X - cap.Width / 2, center.Y + size * 0.10));
        }
    }

    private static Point PointOnCircle(Point center, double radius, double angleDeg)
    {
        double rad = (angleDeg - 90) * Math.PI / 180.0; // -90 so 0° is at the top
        return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
    }
}
