using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TruckSense.App;

public sealed class SmoothScrollViewer : ScrollViewer
{
    readonly Stopwatch clock = Stopwatch.StartNew();
    bool moving;
    double destination, previous;
    public SmoothScrollViewer()
    {
        Loaded += (_, _) => CompositionTarget.Rendering += Frame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= Frame;
        PreviewMouseDown += (_, _) => moving = false;
        PreviewKeyDown += (_, _) => moving = false;
    }
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (ScrollableHeight <= 0) { base.OnPreviewMouseWheel(e); return; }
        if (!moving) destination = VerticalOffset;
        destination = Math.Clamp(destination - e.Delta * .9, 0, ScrollableHeight);
        previous = clock.Elapsed.TotalSeconds; moving = true; e.Handled = true;
    }
    void Frame(object? sender, EventArgs e)
    {
        if (!moving || !IsVisible) return;
        var now = clock.Elapsed.TotalSeconds;
        var dt = Math.Min(now - previous, .1); previous = now;
        destination = Math.Clamp(destination, 0, ScrollableHeight);
        var value = VerticalOffset + (destination - VerticalOffset) * (1 - Math.Exp(-18 * dt));
        if (Math.Abs(destination - value) < .3) { value = destination; moving = false; }
        ScrollToVerticalOffset(value);
    }
}
