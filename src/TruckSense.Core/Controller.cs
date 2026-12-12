using HidSharp;

namespace TruckSense.Core;

public record ControllerInput(double Lx, double Ly, double Rx, double Ry, double L2, double R2,
    int Battery, string Buttons, short GyroX, short GyroY, short GyroZ, bool Touch, int TouchX, int TouchY);

public sealed class DualSenseController : IDisposable
{
    HidStream? stream;
    CancellationTokenSource? cancel;
    Task? reader;
    readonly object gate = new();
    byte sequence;
    int outputLength;
    bool lightsInitialized;
    EffectFrame? lastFrame;
    long lastWrite;
    DateTime nextScan;
    static readonly string[] face = ["□", "×", "○", "△"];
    static readonly string[] others = ["L1", "R1", "L2", "R2", "Create", "Options", "L3", "R3"];
    static readonly string[] directions = ["↑", "↗", "→", "↘", "↓", "↙", "←", "↖"];
    public bool Connected => stream != null;
    public bool Bluetooth { get; private set; }
    public string Status { get; private set; } = "Controller wird gesucht …";
    public ControllerInput? Input { get; private set; }
    public int OutputReportsSent { get; private set; }
    public int LightInitializations { get; private set; }
    public int ConnectionGeneration { get; private set; }
    public void Scan()
    {
        if (Connected || DateTime.UtcNow < nextScan) return;
        nextScan = DateTime.UtcNow.AddSeconds(2);
        foreach (var device in DeviceList.Local.GetHidDevices(0x054c).Where(d => d.ProductID is 0x0ce6 or 0x0df2))
        {
            if (device.GetMaxInputReportLength() < 64) continue;
            try
            {
                if (!device.TryOpen(out var opened)) continue;
                Bluetooth = device.GetMaxOutputReportLength() == 78;
                outputLength = device.GetMaxOutputReportLength();
                opened.ReadTimeout = 500; opened.WriteTimeout = 250;
                // Request full Bluetooth input reports (pairing feature report).
                if (Bluetooth) { try { var feature = new byte[64]; feature[0] = 0x05; opened.GetFeature(feature); } catch (IOException) { } }
                stream = opened; cancel = new();
                lightsInitialized = false; lastFrame = null; sequence = 0;
                OutputReportsSent = 0; LightInitializations = 0;
                ConnectionGeneration++;
                var token = cancel.Token;
                reader = Task.Run(() => ReadLoop(opened, device.GetMaxInputReportLength(), token));
                Status = $"DualSense{(device.ProductID == 0x0df2 ? " Edge" : "")} · {(Bluetooth ? "Bluetooth" : "USB")}";
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Status = ex.Message; }
        }
        Status = "Kein DualSense · USB oder Bluetooth verbinden";
    }
    void ReadLoop(HidStream opened, int length, CancellationToken token)
    {
        var buffer = new byte[length];
        var labels = new List<string>(16);
        uint lastButtons = uint.MaxValue;
        string buttonText = "";
        while (!token.IsCancellationRequested)
        {
            try
            {
                var n = opened.Read(buffer);
                var o = buffer[0] == 0x31 ? 2 : 1;
                if (n < o + 54) continue;
                var buttons = (uint)(buffer[o+7] | buffer[o+8]<<8 | buffer[o+9]<<16);
                if (buttons != lastButtons)
                {
                labels.Clear();
                for (int i = 0; i < 4; i++) if ((buffer[o + 7] & (16 << i)) != 0) labels.Add(face[i]);
                for (int i = 0; i < 8; i++) if ((buffer[o + 8] & (1 << i)) != 0) labels.Add(others[i]);
                if ((buffer[o + 9] & 1) != 0) labels.Add("PS");
                if ((buffer[o + 9] & 2) != 0) labels.Add("Touchpad");
                if ((buffer[o + 9] & 4) != 0) labels.Add("Mic");
                var hat = buffer[o + 7] & 15;
                if (hat < 8) labels.Add(directions[hat]);
                buttonText = string.Join("  ", labels); lastButtons = buttons;
                }
                Input = new((buffer[o] - 127.5) / 127.5, (buffer[o + 1] - 127.5) / 127.5,
                    (buffer[o + 2] - 127.5) / 127.5, (buffer[o + 3] - 127.5) / 127.5,
                    buffer[o + 4] / 255.0, buffer[o + 5] / 255.0,
                    Math.Clamp((buffer[o + 52] & 15) * 10 + 5, 0, 100), buttonText,
                    BitConverter.ToInt16(buffer, o + 15), BitConverter.ToInt16(buffer, o + 17), BitConverter.ToInt16(buffer, o + 19),
                    (buffer[o + 32] & 128) == 0, buffer[o + 33] | ((buffer[o + 34] & 15) << 8),
                    (buffer[o + 34] >> 4) | (buffer[o + 35] << 4));
            }
            catch (TimeoutException) { }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            { if (!token.IsCancellationRequested) Disconnect("Controller getrennt"); return; }
        }
    }
    public void Send(EffectFrame frame)
    {
        lock (gate)
        {
            if (stream == null) return;
            try
            {
                if (!lightsInitialized)
                {
                    WriteReport(DualSenseReport.Build(frame, Bluetooth, sequence++, initializeLights: true));
                    lightsInitialized = true;
                    LightInitializations++;
                }
                if (frame == lastFrame && Environment.TickCount64 - lastWrite < 1000) return;
                var lightsChanged = lastFrame == null || frame.Red != lastFrame.Red || frame.Green != lastFrame.Green || frame.Blue != lastFrame.Blue || frame.PlayerLeds != lastFrame.PlayerLeds;
                WriteReport(DualSenseReport.Build(frame, Bluetooth, sequence++, updateLights: lightsChanged));
                lastFrame = frame; lastWrite = Environment.TickCount64;
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException) { Disconnect("Controller-Ausgabe fehlgeschlagen: " + ex.Message); }
        }
    }
    void WriteReport(byte[] report)
    {
        // Windows HID requires the descriptor's output length (USB is normally 48).
        if (!Bluetooth && outputLength >= 48 && outputLength != report.Length) Array.Resize(ref report, outputLength);
        stream!.Write(report);
        OutputReportsSent++;
    }
    void Disconnect(string status)
    {
        lock (gate)
        {
            cancel?.Cancel(); stream?.Dispose(); stream = null; Input = null; Status = status;
        }
    }
    public void Dispose()
    {
        Send(new(0, 0, 0, 0, 0, 0, 0, 0));
        Disconnect("Controller getrennt");
        cancel?.Dispose();
    }
}
