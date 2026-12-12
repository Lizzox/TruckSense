namespace TruckSense.Core;

public enum IndicatorDirection { None, Left, Right, Hazard }
public readonly record struct IndicatorFrame(byte Mask, bool On);

/// <summary>One sweep per actual ETS2 on-phase, restarted on each rising edge.</summary>
public sealed class IndicatorAnimation
{
    public const double SweepSeconds = .32;
    IndicatorDirection previous;
    bool wasOn, wasTest;
    double epoch, testEpoch, lastTime;
    static readonly byte[] left = [16, 24, 28, 30, 31];
    static readonly byte[] right = [1, 3, 7, 15, 31];
    static readonly byte[] hazard = [4, 14, 31];
    public static byte Sweep(IndicatorDirection direction, double elapsed)
    {
        var steps = direction switch { IndicatorDirection.Left => left, IndicatorDirection.Right => right, IndicatorDirection.Hazard => hazard, _ => null };
        if (steps == null) return 4;
        var progress = double.IsFinite(elapsed) ? Math.Clamp(elapsed / SweepSeconds, 0, 1) : 0;
        return steps[Math.Min((int)(progress * steps.Length), steps.Length - 1)];
    }
    public IndicatorFrame Update(TruckState t, AppSettings settings, double seconds, string? test = null)
    {
        if (!double.IsFinite(seconds)) seconds = lastTime;
        var isTest = test is "Links" or "Rechts" or "Warnblinker";
        var live = t.Connected && !t.Paused;
        var direction = isTest ? test switch { "Links" => IndicatorDirection.Left, "Rechts" => IndicatorDirection.Right, _ => IndicatorDirection.Hazard }
            : live && (t.Hazard || t.Left && t.Right) ? IndicatorDirection.Hazard
            : live && t.Left ? IndicatorDirection.Left : live && t.Right ? IndicatorDirection.Right : IndicatorDirection.None;
        if (!settings.EffectsEnabled || !settings.LightsEnabled)
        { previous = IndicatorDirection.None; wasOn = false; wasTest = false; lastTime = seconds; return new(0, false); }
        var changed = direction != previous || isTest != wasTest || seconds < lastTime;
        if (changed) testEpoch = seconds;
        var phase = Math.Max(0, seconds - testEpoch) % 1;
        var on = direction != IndicatorDirection.None && (isTest ? phase < .5 : t.BlinkOn);
        if (changed || on && !wasOn) epoch = seconds;
        if (isTest) epoch = seconds - phase;
        previous = direction; wasTest = isTest; wasOn = on; lastTime = seconds;
        if (direction == IndicatorDirection.None) return new(4, false);
        return new(on ? Sweep(direction, seconds - epoch) : (byte)0, on);
    }
}
