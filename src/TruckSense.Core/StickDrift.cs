namespace TruckSense.Core;

public readonly record struct StickPoint(double X, double Y);
public sealed record StickAssessment(string Pattern, double BiasX, double BiasY, double Jitter95,
    double Radius99, double DeadzoneX, double DeadzoneY, double RadialDeadzone, bool Reliable, int Samples)
{
    public StickPoint Filter(StickPoint raw) => new(Deadzone(raw.X, DeadzoneX), Deadzone(raw.Y, DeadzoneY));
    public static double Deadzone(double value, double zone)
    {
        if (!double.IsFinite(value)) return 0;
        zone = Math.Clamp(zone, 0, .95);
        return Math.Abs(value) <= zone ? 0 : Math.Sign(value) * Math.Clamp((Math.Abs(value) - zone) / (1 - zone), 0, 1);
    }
}
public sealed record DriftReport(StickAssessment Left, StickAssessment Right, DateTime MeasuredAt)
{
    public bool CanApply => Left.Reliable && Right.Reliable;
}

public static class StickDriftAnalyzer
{
    public static StickAssessment Analyze(IReadOnlyList<StickPoint> samples)
    {
        if (samples.Count < 120) throw new InvalidDataException("Zu wenige frische Messwerte. Mindestens 120 werden benötigt.");
        if (samples.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y) || Math.Abs(p.X) > 1 || Math.Abs(p.Y) > 1))
            throw new InvalidDataException("Ungültige Stickwerte.");
        var xs = samples.Select(p => p.X).Order().ToArray();
        var ys = samples.Select(p => p.Y).Order().ToArray();
        var medianX = Quantile(xs, .5); var medianY = Quantile(ys, .5);
        var radii = samples.Select(p => Math.Sqrt(p.X * p.X + p.Y * p.Y)).Order().ToArray();
        var noise = samples.Select(p => Math.Sqrt(Math.Pow(p.X - medianX, 2) + Math.Pow(p.Y - medianY, 2))).Order().ToArray();
        var bias = Math.Sqrt(medianX * medianX + medianY * medianY);
        var jitter = Quantile(noise, .95);
        var radius99 = Quantile(radii, .995);
        var spikes = noise.Count(n => n > Math.Max(.05, jitter * 3));
        string pattern = radius99 <= .025 ? "Unauffällig" : spikes >= 2 ? "Sprunghafte Ausschläge"
            : jitter >= .018 ? bias >= .025 ? "Versatz + Zittern" : "Zittern / Rauschen"
            : Math.Abs(medianX) > Math.Max(.025, Math.Abs(medianY) * 2) ? "Horizontaler Ruheversatz"
            : Math.Abs(medianY) > Math.Max(.025, Math.Abs(medianX) * 2) ? "Vertikaler Ruheversatz" : "Diagonaler Ruheversatz";
        var margin = spikes >= 2 || jitter >= .018 ? .02 : .012;
        double Zone(IEnumerable<double> values)
        {
            var absolute = values.Select(Math.Abs).Order().ToArray();
            var bound = spikes >= 2 ? absolute[^1] : Quantile(absolute, .995);
            return Math.Ceiling((bound + margin) * 1000) / 1000;
        }
        var dx = Math.Max(.02, Zone(xs)); var dy = Math.Max(.02, Zone(ys));
        var radial = Math.Max(.025, Math.Ceiling((radius99 + margin) * 1000) / 1000);
        var reliable = spikes != 1 && dx <= .35 && dy <= .35 && radius99 <= .5 &&
            Quantile(xs, .99) - Quantile(xs, .01) < .4 && Quantile(ys, .99) - Quantile(ys, .01) < .4;
        if (!reliable) pattern = "Bewegt / starke Abweichung";
        if (spikes == 1) pattern = "Einzelner Ausreißer · erneut testen";
        return new(pattern, medianX, medianY, jitter, radius99, Math.Min(dx, .35), Math.Min(dy, .35), Math.Min(radial, .5), reliable, samples.Count);
    }
    static double Quantile(double[] sorted, double p)
    {
        var at = (sorted.Length - 1) * p; var lo = (int)at; var hi = Math.Min(lo + 1, sorted.Length - 1);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (at - lo);
    }
}
