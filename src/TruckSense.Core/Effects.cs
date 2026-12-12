namespace TruckSense.Core;

public sealed class AppSettings
{
    public bool EffectsEnabled { get; set; } = true;
    public bool TriggersEnabled { get; set; } = true;
    public bool LightsEnabled { get; set; } = true;
    public bool RumbleEnabled { get; set; } = true;
    public double Strength { get; set; } = 40;
    public double Brightness { get; set; } = 70;
    public string Profile { get; set; } = "Touring";
    public string LightMode { get; set; } = "Telemetrie";
}

public record EffectFrame(byte Red, byte Green, byte Blue, byte LeftMotor, byte RightMotor,
    byte BrakeForce, byte ThrottleForce, byte PlayerLeds = 4);

public static class EffectEngine
{
    public static EffectFrame Evaluate(TruckState t, AppSettings s, double seconds, string? test = null, IndicatorFrame? indicatorFrame = null)
    {
        if (!s.EffectsEnabled) return new(0, 0, 0, 0, 0, 0, 0, 0);
        var active = t.Connected && !t.Paused;
        double r = 205, g = 220, b = 195;
        var flash = indicatorFrame?.On ?? seconds % 1 < .5;
        var indicator = active && (t.Left || t.Right || t.Hazard);
        if (s.LightMode == "Regenbogen")
        { r = 128 + 127 * Math.Sin(seconds); g = 128 + 127 * Math.Sin(seconds + 2.094); b = 128 + 127 * Math.Sin(seconds + 4.189); }
        else if (s.LightMode == "RPM" && active)
        { var n = Math.Clamp(t.Rpm / Math.Max(t.RpmMax, 1), 0, 1); r = 255 * n; g = 220 * (1 - n); b = 70; }
        else if (s.LightMode == "Telemetrie")
        {
            // Warnings stay steady. Only actual indicators and explicit tests blink.
            // Low air/oil warnings with the engine switched off are normal, not alerts.
            if (active && t.Engine && t.LowFuel) { r = 255; g = 170; b = 45; }
            if (active && t.Engine && t.Warning) { r = 255; g = 70; b = 45; }
            if (active && t.Brake > .1) { r = 255; g = 25; b = 40; }
            if (indicator) { r = t.BlinkOn ? 255 : 12; g = t.BlinkOn ? 137 : 8; b = 0; }
        }
        if (test is "Links" or "Rechts" or "Warnblinker") { r = flash ? 255 : 0; g = flash ? 137 : 0; b = 0; }
        var strength = Math.Clamp(s.Strength / 100, 0, 1);
        var profile = s.Profile == "Heavy haul" ? 1.25 : s.Profile == "Comfort" ? .65 : 1;
        byte Force(double value) => (byte)Math.Clamp(Math.Round(value * strength * profile * 8), 0, 8);
        var brake = active && s.TriggersEnabled ? Force(.35 + t.Brake * .65 + Math.Min(t.Air / 200, .3)) : (byte)0;
        var throttle = active && s.TriggersEnabled ? Force(.18 + t.Throttle * .3 + Math.Clamp(t.Rpm / Math.Max(t.RpmMax, 1), 0, 1) * .3) : (byte)0;
        var rumble = active && t.Engine && s.RumbleEnabled ? (byte)Math.Clamp((8 + t.Rpm / 200 + Math.Min(Math.Abs(t.Acceleration), 5) * 5) * strength, 0, 70) : (byte)0;
        if (test == "Trigger") { brake = Force(.65); throttle = Force(.5); }
        if (test == "Vibration" && s.RumbleEnabled) rumble = (byte)(100 * strength);
        var dim = s.LightsEnabled ? Math.Clamp(s.Brightness / 100, 0, 1) : 0;
        var direction = test == "Links" ? IndicatorDirection.Left : test == "Rechts" ? IndicatorDirection.Right : test == "Warnblinker" ? IndicatorDirection.Hazard
            : indicator ? t.Hazard || t.Left && t.Right ? IndicatorDirection.Hazard : t.Left ? IndicatorDirection.Left : IndicatorDirection.Right : IndicatorDirection.None;
        var on = test is "Links" or "Rechts" or "Warnblinker" ? flash : t.BlinkOn;
        var leds = indicatorFrame?.Mask ?? (direction == IndicatorDirection.None ? (byte)4 : on ? IndicatorAnimation.Sweep(direction, seconds % 1) : (byte)0);
        return new((byte)(r * dim), (byte)(g * dim), (byte)(b * dim), rumble, (byte)(rumble / 2), brake, throttle, (byte)(s.LightsEnabled ? leds : 0));
    }
}

public static class DualSenseReport
{
    // Common Sony output payload: trigger blocks at 10 and 21; RGB at 44..46.
    public static byte[] Build(EffectFrame f, bool bluetooth, byte sequence = 0, bool initializeLights = false, bool updateLights = true)
    {
        var data = new byte[bluetooth ? 78 : 63];
        var o = bluetooth ? 3 : 1;
        data[0] = bluetooth ? (byte)0x31 : (byte)0x02;
        if (bluetooth) { data[1] = (byte)((sequence & 15) << 4); data[2] = 0x10; }
        data[o] = 0x0f; // compatible rumble, haptic select, both adaptive triggers
        data[o + 1] = updateLights ? (byte)0x14 : (byte)0; // RGB and player LEDs; leave microphone indicator alone
        data[o + 2] = f.RightMotor; data[o + 3] = f.LeftMotor;
        Trigger(data, o + 10, f.ThrottleForce);
        Trigger(data, o + 21, f.BrakeForce);
        // LIGHT_OUT starts a hardware fade. It must never be repeated in normal frames.
        if (initializeLights)
        {
            Array.Clear(data, o, 47);
            data[o + 38] = 0x02; data[o + 41] = 0x02;
        }
        if (!initializeLights)
        {
            data[o + 43] = (byte)((f.PlayerLeds & 0x1f) | 0x20); // immediate player LEDs, no built-in fade smearing the sweep
            data[o + 44] = f.Red; data[o + 45] = f.Green; data[o + 46] = f.Blue;
        }
        if (bluetooth)
        {
            var crc = Crc32(data.AsSpan(0, 74));
            BitConverter.TryWriteBytes(data.AsSpan(74), crc);
        }
        return data;
    }
    static void Trigger(byte[] b, int o, byte force)
    {
        if (force == 0) { b[o] = 0x05; return; }
        b[o] = 0x21; // feedback effect: 10 zones, each three bits of force
        const ushort mask = 0x03fc; // free travel in first two zones
        b[o + 1] = (byte)(mask & 255); b[o + 2] = (byte)(mask >> 8);
        uint zones = 0;
        for (int i = 2; i < 10; i++) zones |= (uint)(Math.Clamp((int)force, 1, 8) - 1) << (3 * i);
        BitConverter.TryWriteBytes(b.AsSpan(o + 3, 4), zones);
    }
    public static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xffffffff;
        void Feed(byte value) { crc ^= value; for (int j = 0; j < 8; j++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0); }
        Feed(0xa2);
        foreach (var b in bytes) Feed(b);
        return ~crc;
    }
}
