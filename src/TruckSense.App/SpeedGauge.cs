using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace TruckSense.App;

public abstract class AnimatedInstrument : FrameworkElement
{
    static readonly Dictionary<string, SolidColorBrush> inks = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    double previous;
    bool rendering;
    public bool Suspended { get; set; }
    protected AnimatedInstrument()
    {
        Loaded += (_, _) => RequestFrame();
        Unloaded += (_, _) => StopFrames();
        IsVisibleChanged += (_, _) => { if (IsVisible) RequestFrame(); else StopFrames(); };
    }
    protected void RequestFrame()
    {
        if (rendering || !IsLoaded || !IsVisible || Suspended) return;
        previous = clock.Elapsed.TotalSeconds - 1.0/30; rendering = true; CompositionTarget.Rendering += Frame;
    }
    void StopFrames() { if (!rendering) return; CompositionTarget.Rendering -= Frame; rendering = false; }
    void Frame(object? sender, EventArgs e)
    {
        var now = clock.Elapsed.TotalSeconds; var dt = now - previous;
        if (dt < 1.0/30) return;
        previous = now;
        if (!IsVisible || Suspended) { StopFrames(); return; }
        var moving = Advance(Math.Min(dt, .1)); InvalidateVisual();
        if (!moving) StopFrames();
    }
    protected abstract bool Advance(double dt);
    public void Resume() { Suspended = false; RequestFrame(); }
    protected static double Follow(double current, double target, double dt, double response = 14) => current + (target - current) * (1 - Math.Exp(-response * dt));
    protected static SolidColorBrush Ink(string hex)
    {
        if (inks.TryGetValue(hex, out var cached)) return cached;
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); inks[hex] = b; return b;
    }
    protected void Fit(DrawingContext dc, double width, double height)
    {
        var scale = Math.Min(ActualWidth / width, ActualHeight / height);
        dc.PushTransform(new TranslateTransform((ActualWidth - width * scale) / 2, (ActualHeight - height * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
    }
    protected void Text(DrawingContext dc, string text, double size, Brush ink, double x, double y, bool bold = false)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point(x - ft.Width / 2, y));
    }
    protected static Geometry Shape(string data) { var g = Geometry.Parse(data); g.Freeze(); return g; }
}

public sealed class SpeedGauge : AnimatedInstrument
{
    static readonly Brush White = Ink("#F4F4F4"), Muted = Ink("#757575"), Track = Ink("#262626"), Minor = Ink("#404040"), Amber = Ink("#FFC579");
    double displayed;
    double speed, limit;
    bool active;
    public double Speed { get => speed; set { if (Math.Abs(speed-value)<.01) return;speed=value;RequestFrame(); } }
    public bool Active { get => active; set { if(active==value)return;active=value;RequestFrame(); } }
    public double Limit { get => limit; set { if(Math.Abs(limit-value)<.1)return;limit=value;RequestFrame(); } }
    protected override bool Advance(double dt)
    {
        var target = Active ? Math.Abs(Speed) : 0;
        displayed = Follow(displayed,target,dt,10);
        if(Math.Abs(target-displayed)<.015) {displayed=target;return false;}
        return true;
    }
    static Point P(double a, double r) { a *= Math.PI / 180; return new(230 + Math.Cos(a) * r, 162 + Math.Sin(a) * r); }
    static Geometry Arc(double start, double sweep, double radius)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(P(start, radius), false, false); c.ArcTo(P(start + sweep, radius), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false); }
        g.Freeze(); return g;
    }
    static readonly Geometry OuterArc = Arc(140, 260, 132);
    protected override void OnRender(DrawingContext dc)
    {
        Fit(dc, 460, 315);
        var angle = Math.Clamp(displayed / 140, 0, 1) * 260;
        var accent = Active && Limit > 0 && displayed > Limit + 1 ? Amber : White;
        dc.DrawGeometry(null, new Pen(Track, 5), OuterArc);
        if (Active && angle > .05) dc.DrawGeometry(null, new Pen(accent, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Arc(140, angle, 132));
        for (int i = 0; i <= 70; i++)
        {
            var major = i % 10 == 0; var a = 140 + i / 70.0 * 260;
            dc.DrawLine(new Pen(major ? Muted : Minor, major ? 1.5 : 1), P(a, 118), P(a, major ? 106 : 112));
            if (major) { var pos = P(a, 91); Text(dc, (i * 2).ToString(), 10, Muted, pos.X, pos.Y - 7); }
        }
        if (Active)
        {
            var pointer = new StreamGeometry(); using (var c = pointer.Open()) { c.BeginFigure(P(140 + angle, 125), true, true); c.LineTo(P(138 + angle, 141), true, false); c.LineTo(P(142 + angle, 141), true, false); }
            dc.DrawGeometry(accent, null, pointer);
        }
        Text(dc, Active ? displayed.ToString("0.0", CultureInfo.InvariantCulture) : "—", 70, White, 230, 107, true);
        Text(dc, "km/h", 12, Muted, 230, 190);
        if (Limit > 0 && Active)
        {
            dc.DrawRoundedRectangle(Ink("#191919"), new Pen(Track, 1), new Rect(197, 232, 66, 29), 14, 14);
            Text(dc, $"{Limit:0}  LIMIT", 10, accent, 230, 240);
        }
        else Text(dc, Active ? "LIVE / ETS2" : "WARTET AUF TELEMETRIE", 9, Muted, 230, 241);
        dc.Pop(); dc.Pop();
    }
}
