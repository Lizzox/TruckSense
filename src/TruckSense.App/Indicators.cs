using System.Windows;
using System.Windows.Media;

namespace TruckSense.App;

/// <summary>Resolution-independent 24px outline icons, drawn locally.</summary>
public sealed class Symbol : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(Symbol), new FrameworkPropertyMetadata("Gauge", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(nameof(Foreground), typeof(Brush), typeof(Symbol), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    static readonly Dictionary<string, Geometry> paths = new()
    {
        ["Fuel"] = G("M4 21V5Q4 3 6 3H12Q14 3 14 5V21M3 21H16M5 10H13M6 5H12V8H6ZM14 12H16Q18 12 18 14V17Q18 20 20 19Q21 19 21 17V8L18 5M19 6V10H21"),
        ["Temperature"] = G("M9 15V5A3 3 0 0 1 15 5V15A5 5 0 1 1 9 15M12 8V18M18 5H21M18 9H20"),
        ["Pressure"] = G("M4 19A10 10 0 1 1 20 19M12 12L17 7M7 17H17M5 9L7 10M12 3V6M19 9L17 10"),
        ["Roll"] = G("M3 16H21M5 11L19 7M12 3V7M12 17V21M7 11L9 16H15L17 9"),
        ["Engine"] = G("M3 9H6L8 6H16V9H19V12H22V18H19L17 20H7L5 17H3ZM1 11V16M10 3V6M7 3H14"),
        ["Gear"] = G("M6 4V20M18 4V20M6 12H18M12 4V12M4 4H8M10 4H14M16 4H20M4 20H8M16 20H20"),
        ["Acceleration"] = G("M3 18H21M5 14L10 9L14 12L20 5M15 5H20V10"),
        ["Controller"] = G("M7 7H17Q21 7 22 17Q22 21 19 20L16 17H8L5 20Q2 21 2 17Q3 7 7 7ZM5 11H9M7 9V13M16 11H16.1M19 13H19.1"),
        ["Battery"] = G("M3 7H19V17H3ZM21 10V14M6 10V14M9 10V14M12 10V14"),
        ["Route"] = G("M5 6A2 2 0 1 1 5 2A2 2 0 0 1 5 6ZM5 8V14Q5 17 10 17H15Q20 17 20 12V8M17 5H23M20 2V8M9 21H15"),
        ["Left"] = G("M20 12H4M10 6L4 12L10 18"),
        ["Right"] = G("M4 12H20M14 6L20 12L14 18"),
        ["Hazard"] = G("M12 3L22 21H2ZM12 9V14M12 17V18"),
        ["Stop"] = G("M5 5H19V19H5Z"),
        ["Vibration"] = G("M3 7L1 10L3 13L1 16M21 7L23 10L21 13L23 16M8 4H16V20H8Z"),
        ["Trigger"] = G("M5 19V9Q5 4 11 4H19V10H14Q11 10 11 14V19ZM5 15H11"),
        ["Clock"] = G("M12 2A10 10 0 1 1 12 22A10 10 0 0 1 12 2ZM12 6V12L16 15"),
        ["Info"] = G("M12 2A10 10 0 1 1 12 22A10 10 0 0 1 12 2ZM12 10V17M12 6V7"),
        ["Light"] = G("M8 15Q3 10 7 5Q12 0 17 5Q21 10 16 15V18H8ZM9 21H15M9 18H15"),
        ["Settings"] = G("M3 6H21M3 12H21M3 18H21M7 3V9M16 9V15M10 15V21")
    };
    static Geometry G(string value) { var g = Geometry.Parse(value); g.Freeze(); return g; }
    protected override void OnRender(DrawingContext dc)
    {
        var scale = Math.Min(ActualWidth, ActualHeight) / 24;
        dc.PushTransform(new TranslateTransform((ActualWidth - scale * 24) / 2, (ActualHeight - scale * 24) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawGeometry(null, new Pen(Foreground, 1.65) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, paths.GetValueOrDefault(Kind, paths["Pressure"]));
        dc.Pop(); dc.Pop();
    }
}

public sealed class SegmentMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(SegmentMeter), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(SegmentMeter), new FrameworkPropertyMetadata(8d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    static readonly Brush on = new SolidColorBrush(Color.FromRgb(215, 245, 174)), off = new SolidColorBrush(Color.FromRgb(45, 45, 45));
    protected override void OnRender(DrawingContext dc)
    {
        var count = Math.Clamp((int)Maximum, 1, 16); var width = Math.Max(0, (ActualWidth - (count - 1) * 3) / count);
        for (int i = 0; i < count; i++) dc.DrawRoundedRectangle(i < Math.Round(Value) ? on : off, null, new Rect(i * (width + 3), 0, width, ActualHeight), 1.5, 1.5);
    }
}

public sealed class BalanceMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(BalanceMeter), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    protected override void OnRender(DrawingContext dc)
    {
        var middle = ActualHeight / 2;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(43, 43, 43)), null, new Rect(0, middle - 2, ActualWidth, 4), 2, 2);
        dc.DrawLine(new Pen(Brushes.Gray, 1), new Point(ActualWidth / 2, 0), new Point(ActualWidth / 2, ActualHeight));
        var x = 4 + (Math.Clamp(Value / 20, -1, 1) + 1) / 2 * Math.Max(0, ActualWidth - 8);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(215, 245, 174)), null, new Point(x, middle), 4, 4);
    }
}
