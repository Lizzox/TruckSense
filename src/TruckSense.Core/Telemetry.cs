using System.IO.MemoryMappedFiles;
using System.Text;
using System.Runtime.Versioning;

namespace TruckSense.Core;

public record TruckState
{
    public bool Connected { get; init; }
    public bool Paused { get; init; }
    public double Speed { get; init; }
    public double Acceleration { get; init; }
    public double Fuel { get; init; }
    public double FuelCapacity { get; init; }
    public double Rpm { get; init; }
    public double RpmMax { get; init; } = 2500;
    public int Gear { get; init; }
    public int Retarder { get; init; }
    public double Roll { get; init; }
    public double Throttle { get; init; }
    public double Brake { get; init; }
    public double Water { get; init; }
    public double Oil { get; init; }
    public double Air { get; init; }
    public double Voltage { get; init; }
    public double Odometer { get; init; }
    public double RouteKm { get; init; }
    public double RouteMinutes { get; init; }
    public double SpeedLimit { get; init; }
    public double Wear { get; init; }
    public bool Engine { get; init; }
    public bool Left { get; init; }
    public bool Right { get; init; }
    public bool Hazard { get; init; }
    public bool BlinkOn { get; init; }
    public bool LowFuel { get; init; }
    public bool Warning { get; init; }
    public bool ParkBrake { get; init; }
    public string Truck { get; init; } = "Kein Truck verbunden";
    public string Destination { get; init; } = "Keine aktive Route";
    public string Cargo { get; init; } = "Keine Fracht";
    public double FuelPercent => FuelCapacity > 0 ? Math.Clamp(Fuel / FuelCapacity * 100, 0, 100) : 0;
}

/// <summary>RenCloud shared-memory layout, plugin revision 12 (MIT). No writes to the game.</summary>
public static class TelemetryDecoder
{
    public static TruckState Decode(byte[] b)
    {
        if (b.Length < 4000) throw new InvalidDataException("Telemetrie-Paket zu kurz.");
        uint U(int o) => BitConverter.ToUInt32(b, o);
        int I(int o) => BitConverter.ToInt32(b, o);
        double F(int o) { var v = BitConverter.ToSingle(b, o); return float.IsFinite(v) ? v : 0; }
        bool B(int o) => b[o] != 0;
        string S(int o) => Encoding.UTF8.GetString(b, o, 64).Split('\0')[0].Trim();
        if (U(40) != 12) throw new InvalidDataException($"SCS-Plugin-Revision {U(40)} nicht unterstützt. Revision 12 installieren.");
        if (U(52) != 1) throw new InvalidDataException("Diese Version unterstützt nur ETS2.");
        var roll = BitConverter.ToDouble(b, 2240);
        return new TruckState
        {
            Connected = B(0), Paused = B(4), Speed = F(948) * 3.6, Rpm = F(952),
            RpmMax = F(740), FuelCapacity = F(704), Fuel = F(1000),
            Throttle = Math.Clamp(F(976), 0, 1), Brake = Math.Clamp(F(980), 0, 1),
            Gear = I(508), Retarder = (int)U(108), Acceleration = -F(1900),
            Roll = double.IsFinite(roll) ? roll * 360 : 0,
            Water = F(1024), Oil = F(1020), Air = F(992), Voltage = F(1028),
            Wear = F(1036), Odometer = F(1056), RouteKm = F(1060) / 1000,
            RouteMinutes = F(1064) / 60, SpeedLimit = F(1068) * 3.6,
            Engine = B(1576), Left = B(1578), Right = B(1579),
            BlinkOn = B(1580) || B(1581), Hazard = B(1588), ParkBrake = B(1566),
            LowFuel = B(1570), Warning = B(1568) || B(1569) || B(1572) || B(1573) || B(1574),
            Truck = $"{S(2364)} {S(2492)}".Trim(), Destination = S(2748), Cargo = S(2620)
        };
    }
}

[SupportedOSPlatform("windows")]
public sealed class TelemetryReader : IDisposable
{
    readonly string memoryName;
    public TelemetryReader(string memoryName = @"Local\SCSTelemetry") { this.memoryName = memoryName; }
    MemoryMappedFile? map;
    MemoryMappedViewAccessor? view;
    readonly byte[] buffer = new byte[32768];
    ulong lastTimestamp;
    DateTime lastChange;
    long nextAttempt;
    TruckState? cached;
    public string Status { get; private set; } = "Warte auf ETS2 / SCS-Plugin";
    public TruckState Read()
    {
        try
        {
            if (map == null)
            {
                if (Environment.TickCount64 < nextAttempt) return new();
                map = MemoryMappedFile.OpenExisting(memoryName, MemoryMappedFileRights.Read);
                view = map.CreateViewAccessor(0, 32768, MemoryMappedFileAccess.Read);
                lastChange = DateTime.UtcNow;
            }
            // The upstream layout has no seqlock. Reject a frame if its timestamp changes during copy.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var before = view!.ReadUInt64(8);
                if (cached != null && before == lastTimestamp && cached.Paused == (view.ReadByte(4)!=0) && cached.Connected == (view.ReadByte(0)!=0))
                    return Current(cached);
                view.ReadArray(0, buffer, 0, buffer.Length);
                if (before != view.ReadUInt64(8)) continue;
                var state = TelemetryDecoder.Decode(buffer);
                if (before != lastTimestamp) { lastTimestamp = before; lastChange = DateTime.UtcNow; }
                cached = state;
                // SCS freezes the simulation timestamp while in menus. Keep the last
                // values visible as PAUSED, and the effect engine releases all forces.
                return Current(state);
            }
            Status = "Telemetrie wird synchronisiert";
        }
        catch (FileNotFoundException) { Dispose(); nextAttempt = Environment.TickCount64+1000; Status = "Warte auf ETS2 / SCS-Plugin"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { Dispose(); nextAttempt = Environment.TickCount64+1000; Status = ex.Message; }
        return new();
    }
    TruckState Current(TruckState state)
    {
        if (!state.Paused && DateTime.UtcNow-lastChange > TimeSpan.FromSeconds(3)) {Status="Keine aktuellen Spieldaten";return new();}
        Status = !state.Connected ? "ETS2-SDK inaktiv" : state.Paused ? "ETS2 pausiert" : "ETS2 live · SCS SDK";
        return state;
    }
    public void Dispose() { view?.Dispose(); map?.Dispose(); view = null; map = null; cached = null; }
}

public static class DemoTelemetry
{
    public static TruckState At(double t) => new()
    {
        Connected = true, Speed = 73 + Math.Sin(t / 7) * 11, Acceleration = Math.Cos(t / 7) * .44,
        Fuel = 472.9 - t * .002, FuelCapacity = 600, Rpm = 1340 + Math.Sin(t / 7) * 210,
        Gear = 10, Retarder = 0, Roll = Math.Sin(t / 4) * 1.4, Throttle = .35 + Math.Sin(t / 7) * .2,
        Brake = 0, Water = 86, Oil = 92, Air = 118, Voltage = 27.8, Odometer = 128472.3,
        RouteKm = Math.Max(0, 214 - t * .02), RouteMinutes = 172, SpeedLimit = 80, Engine = true,
        Truck = "Scania S 730", Destination = "Hamburg", Cargo = "Maschinenteile · 18,4 t",
        Left = t % 40 > 32, BlinkOn = t % 1 < .5
    };
}
