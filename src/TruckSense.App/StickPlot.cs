using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TruckSense.Core;

namespace TruckSense.App;

public sealed class StickPlot : FrameworkElement
{
    StickPoint point;
    StickAssessment? assessment;
    IReadOnlyList<StickPoint>? history;
    bool preview, connected;
    static readonly Brush grid = new SolidColorBrush(Color.FromRgb(52, 52, 52));
    static readonly Brush cloud = new SolidColorBrush(Color.FromArgb(110, 255, 190, 100));
    static readonly Brush mint = new SolidColorBrush(Color.FromRgb(215, 245, 174));
    public void Update(StickPoint value, StickAssessment? result, IReadOnlyList<StickPoint>? samples, bool showPreview, bool hasController)
    {
        var changed = point != value || assessment != result || history?.Count != samples?.Count || preview != showPreview || connected != hasController;
        // History can be the same mutable list: measuring adds points even when the latest value is unchanged.
        changed |= samples != null && samples.Count != historyCount;
        point = value; assessment = result; history = samples; historyCount = samples?.Count ?? 0; preview = showPreview; connected = hasController;
        if (changed && IsVisible) InvalidateVisual();
    }
    int historyCount;
    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight - 22); var r = Math.Max(1, size / 2 - 12);
        var center = new Point(ActualWidth / 2, size / 2);
        Point P(StickPoint p) => new(center.X + p.X * r, center.Y + p.Y * r);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(12, 12, 12)), new Pen(grid, 1), center, r, r);
        dc.DrawEllipse(null, new Pen(grid, .6), center, r / 2, r / 2);
        dc.DrawLine(new Pen(grid, .7), new(center.X - r, center.Y), new(center.X + r, center.Y));
        dc.DrawLine(new Pen(grid, .7), new(center.X, center.Y - r), new(center.X, center.Y + r));
        if (assessment is { Reliable: true } a)
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(30, 215, 245, 174)), new Pen(mint, .8), new Rect(center.X - a.DeadzoneX * r, center.Y - a.DeadzoneY * r, a.DeadzoneX * r * 2, a.DeadzoneY * r * 2), 1, 1);
        if (history != null) foreach (var sample in history) dc.DrawEllipse(cloud, null, P(sample), 1.4, 1.4);
        if (connected)
        {
            dc.DrawEllipse(Brushes.White, null, P(point), 3.2, 3.2);
            if (preview && assessment is { Reliable: true } result) dc.DrawEllipse(mint, new Pen(Brushes.Black, 1), P(result.Filter(point)), 3.8, 3.8);
        }
        var text = connected ? $"X {point.X * 100:+0.0;-0.0;0.0}%   Y {point.Y * 100:+0.0;-0.0;0.0}%" : "Controller verbinden";
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, Brushes.Gray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, size + 2));
    }
}
