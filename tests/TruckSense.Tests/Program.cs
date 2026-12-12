using System.Text;
using TruckSense.Core;

int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); passed++; }
var packet = new byte[32768];
void U(int offset, uint value) => BitConverter.GetBytes(value).CopyTo(packet, offset);
void F(int offset, float value) => BitConverter.GetBytes(value).CopyTo(packet, offset);
void S(int offset, string value) => Encoding.UTF8.GetBytes(value).CopyTo(packet, offset);
U(40, 12); U(52, 1); packet[0] = 1;
F(948, 25); F(704, 600); F(1000, 472.9f); F(952, 1400); F(1900, -1.5f);
U(108, 3); U(508, 10); F(1024, 86); F(1060, 214000); F(1068, 80 / 3.6f);
BitConverter.GetBytes(-.01).CopyTo(packet, 2240); S(2364, "Scania"); S(2492, "S 730");
packet[1578] = 1; packet[1580] = 1;
var t = TelemetryDecoder.Decode(packet);
Check(Math.Abs(t.Speed - 90) < .001, "SCS m/s -> km/h");
Check(Math.Abs(t.FuelPercent - 78.8167) < .01, "SCS fuel and capacity offsets");
Check(t.Gear == 10 && t.Retarder == 3, "SCS gear and retarder offsets");
Check(Math.Abs(t.Acceleration - 1.5) < .001 && Math.Abs(t.Roll + 3.6) < .001, "Acceleration sign and roll turns -> degrees");
Check(t.Truck == "Scania S 730" && t.RouteKm == 214, "SCS UTF-8 truck and navigation");
Check(t.Left && t.BlinkOn && !t.Right, "SCS indicator offsets");
U(40, 99); bool rejected = false; try { TelemetryDecoder.Decode(packet); } catch (InvalidDataException) { rejected = true; }
Check(rejected, "Reject incompatible shared memory revision"); U(40, 12);
U(52, 2); rejected = false; try { TelemetryDecoder.Decode(packet); } catch (InvalidDataException) { rejected = true; }
Check(rejected, "Reject ATS in ETS2-only app"); U(52, 1);
F(948, float.NaN); Check(TelemetryDecoder.Decode(packet).Speed == 0, "Nonfinite telemetry is sanitized");
var settings = new AppSettings();
var neutral = EffectEngine.Evaluate(new(), settings, 0);
Check(neutral.BrakeForce == 0 && neutral.ThrottleForce == 0 && neutral.LeftMotor == 0, "No trigger force or rumble without game");
var paused = EffectEngine.Evaluate(t with { Paused = true }, settings, 0);
Check(paused.BrakeForce == 0 && paused.ThrottleForce == 0, "Pause releases triggers");
var left = EffectEngine.Evaluate(t, settings, 0);
Check(left.Red > left.Green && left.Blue == 0 && left.PlayerLeds == 16, "Telemetry indicator starts sweep on rightmost LED for left turn");
var hazard = EffectEngine.Evaluate(t with { Hazard = true }, settings, 0);
Check(hazard.PlayerLeds == 4, "Hazard sweep starts in the center");
settings.EffectsEnabled = false;
var stopped = EffectEngine.Evaluate(t, settings, 0, "Trigger");
Check(stopped == new EffectFrame(0, 0, 0, 0, 0, 0, 0, 0), "Master stop overrides tests and telemetry");
var frame = new EffectFrame(10, 20, 30, 40, 50, 4, 6, 31);
var usb = DualSenseReport.Build(frame, false);
Check(usb.Length == 63 && usb[0] == 2 && usb[45] == 10 && usb[47] == 30, "USB output report header and RGB");
Check(usb[11] == 0x21 && usb[22] == 0x21 && usb[12] == 0xfc && usb[13] == 3, "Both adaptive trigger zones encoded");
var off = DualSenseReport.Build(new(0, 0, 0, 0, 0, 0, 0), false);
Check(off[11] == 5 && off[22] == 5, "Neutral report explicitly releases triggers");
var bt = DualSenseReport.Build(frame, true, 17);
Check(bt.Length == 78 && bt[0] == 0x31 && bt[1] == 0x10 && bt[2] == 0x10, "Bluetooth header and sequence wrap");
// Independent bit-by-bit polynomial implementation, including Sony output prefix.
uint crc = uint.MaxValue;
foreach (byte value in new byte[] { 0xa2 }.Concat(bt.Take(74)))
{ uint v = value; for (int j = 0; j < 8; j++) { var carry = (crc ^ v) & 1; crc >>= 1; if (carry != 0) crc ^= 0xedb88320; v >>= 1; } }
Check(BitConverter.ToUInt32(bt, 74) == ~crc, "Bluetooth checksum validated independently");
Check(usb[39] == 0 && usb[42] == 0, "Normal updates never restart hardware light fade");
var init = DualSenseReport.Build(frame, false, initializeLights: true);
Check(init[1] == 0 && init[2] == 0 && init[39] == 2 && init[42] == 2 && init[45] == 0, "Light setup is a separate initialization-only packet");
var triggersOnly = DualSenseReport.Build(frame, false, updateLights: false);
Check(triggersOnly[2] == 0 && triggersOnly[11] == 0x21, "Trigger updates leave LED ownership flags untouched");
settings.EffectsEnabled = true;
var warning = t with { Engine = true, Warning = true, Left = false, Right = false, Hazard = false, Brake = 0 };
Check(EffectEngine.Evaluate(warning, settings, 0) == EffectEngine.Evaluate(warning, settings, .7), "System warning is steady, not constant LED flashing");
var engineOff = EffectEngine.Evaluate(warning with { Engine = false }, settings, 0);
Check(engineOff == EffectEngine.Evaluate(warning with { Engine = false, Warning = false }, settings, 0), "Engine-off low-pressure warnings do not override ambient LEDs");
Console.WriteLine($"\n{passed} checks passed.");

var directionMasks = new[] { 0d, .07, .14, .21, .29 }.Select(s => IndicatorAnimation.Sweep(IndicatorDirection.Left, s)).ToArray();
Check(directionMasks.SequenceEqual(new byte[] {16,24,28,30,31}), "Left wipe: right -> left, progressive fill");
Check(new[] { 0d, .07, .14, .21, .29 }.Select(s => IndicatorAnimation.Sweep(IndicatorDirection.Right, s)).SequenceEqual(new byte[] {1,3,7,15,31}), "Right wipe: left -> right, progressive fill");
Check(new[] { 0d, .12, .25 }.Select(s => IndicatorAnimation.Sweep(IndicatorDirection.Hazard, s)).SequenceEqual(new byte[] {4,14,31}), "Hazard wipe: center -> outer pair");
var animation = new IndicatorAnimation();
Check(animation.Update(t, settings, 100).Mask == 16 && animation.Update(t, settings, 100.15).Mask == 28, "Sweep starts at the actual live blink edge, not the global clock");
Check(animation.Update(t with { BlinkOn = false }, settings, 100.3).Mask == 0 && animation.Update(t, settings, 100.7).Mask == 16, "Off phase blanks and next blink restarts sweep");
Check(animation.Update(t with { Left = false, Right = true }, settings, 100.75).Mask == 1, "Changing direction restarts from the opposite side");
Check(animation.Update(t with { Paused = true }, settings, 100.8).Mask == 4, "Pause stops sweep and restores idle indicator");
settings.LightsEnabled = false; Check(animation.Update(t, settings, 101).Mask == 0, "Disabled light output overrides sweep"); settings.LightsEnabled = true;
var laboratory = new IndicatorAnimation();
Check(laboratory.Update(new(), settings, 7.7, "Warnblinker").Mask == 4 && laboratory.Update(new(), settings, 7.85, "Warnblinker").Mask == 14 && laboratory.Update(new(), settings, 8.3, "Warnblinker").Mask == 0 && laboratory.Update(new(), settings, 8.71, "Warnblinker").Mask == 4, "Lab animation has a local epoch and repeats with off phases");
Check((usb[44] & 0x1f) == 31 && (usb[44] & 0x20) != 0, "Hardware player LEDs use five-bit mask and immediate transition flag");

var quiet = Enumerable.Range(0,180).Select(i => new StickPoint(.004 + Math.Sin(i) * .001, -.003 + Math.Cos(i) * .001)).ToArray();
var healthy = StickDriftAnalyzer.Analyze(quiet);
Check(healthy.Reliable && healthy.Pattern == "Unauffällig" && healthy.DeadzoneX == .02 && healthy.DeadzoneY == .02, "Quiet stick keeps small safe deadzone");
var biased = StickDriftAnalyzer.Analyze(quiet.Select(p => p with { X = p.X + .11 }).ToArray());
Check(biased.Pattern == "Horizontaler Ruheversatz" && biased.DeadzoneX > .12 && biased.DeadzoneY == .02, "Stable horizontal drift gets an independent X deadzone");
var jittery = StickDriftAnalyzer.Analyze(Enumerable.Range(0,180).Select(i => new StickPoint(Math.Sin(i) * .05,Math.Cos(i) * .05)).ToArray());
Check(jittery.Pattern == "Zittern / Rauschen" && jittery.DeadzoneX > .06 && jittery.DeadzoneY > .06, "Multidirectional jitter gets margins on both axes");
var spikeData = quiet.ToArray(); for (var i = 0; i < 3; i++) spikeData[i] = new(.16, 0);
var spiky = StickDriftAnalyzer.Analyze(spikeData);
Check(spiky.Pattern == "Sprunghafte Ausschläge" && spiky.DeadzoneX >= .17, "Intermittent spikes are included instead of averaged away");
var movement = StickDriftAnalyzer.Analyze(Enumerable.Range(0,180).Select(i=>new StickPoint(Math.Sin(i) * .8,0)).ToArray());
Check(!movement.Reliable, "Movement or severe faults do not produce an applicable auto fix");
rejected=false;try {StickDriftAnalyzer.Analyze(quiet.Take(30).ToArray());}catch(InvalidDataException){rejected=true;}
Check(rejected,"Insufficient fresh samples rejected");
rejected=false;try {StickDriftAnalyzer.Analyze(quiet.Select((p,i)=>i==0?new StickPoint(double.NaN,0):p).ToArray());}catch(InvalidDataException){rejected=true;}
Check(rejected,"Nonfinite drift sample rejected");
var singleSpike = quiet.ToArray(); singleSpike[0] = new(.18,0);
Check(!StickDriftAnalyzer.Analyze(singleSpike).Reliable, "A single unexplained spike requires a new measurement instead of an oversized fix");
Check(biased.Filter(new(.11, .005)) == new StickPoint(0,0) && Math.Abs(biased.Filter(new(1,-1)).X-1)<.00001 && biased.Filter(new(1,-1)).Y==-1, "Deadzone preview suppresses drift and retains full-range output");

const string controls = "SiiNunit\r\n{\r\n config_lines[1]: \"input j_steer `joy.x`\"\r\n config_lines[2]: \"input j_look_lr `joy.rx`\"\r\n config_lines[3]: \"input j_look_ud `joy.ry`\"\r\n config_lines[4]: \"constant c_steer_dz 0.160000\"\r\n config_lines[5]: \"constant c_lr_dz 0.160000\"\r\n config_lines[6]: \"constant c_ud_dz 0.160000\"\r\n config_lines[7]: \"constant untouched 0.55\"\r\n}\r\n";
var driftReport = new DriftReport(biased, jittery, DateTime.UtcNow);
var patch = Ets2DeadzoneFix.Prepare(controls,driftReport);
Check(patch.Changes.Count==3 && patch.Changes[0].After==biased.DeadzoneX && patch.Changes[1].After==jittery.DeadzoneX && patch.Changes[2].After==jittery.DeadzoneY && patch.Updated.Contains("constant untouched 0.55"), "ETS2 patch maps measured axes and preserves unrelated configuration");
rejected=false;try{Ets2DeadzoneFix.Prepare(controls.Replace("joy.rx","joy2.rx"),driftReport);}catch(InvalidDataException){rejected=true;}
Check(rejected,"Mixed controller devices rejected before any write");
rejected=false;try{Ets2DeadzoneFix.Prepare(controls.Replace("joy.x","joy.x * 2"),driftReport);}catch(InvalidDataException){rejected=true;}
Check(rejected,"Custom axis expression rejected instead of guessed");
rejected=false;try{Ets2DeadzoneFix.Prepare(controls.Replace("input j_steer `joy.x`","input j_steer `joy.x` input j_steer `joy.y * 2`"),driftReport);}catch(InvalidDataException){rejected=true;}
Check(rejected,"Duplicate axis aliases rejected even if one looks supported");
var testRoot = Path.Combine(Path.GetTempPath(),"TruckSense-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(testRoot);
try
{
 var testFile=Path.Combine(testRoot,"controls.sii");File.WriteAllText(testFile,controls,new UTF8Encoding(true));var original=File.ReadAllBytes(testFile);
 rejected=false;try{Ets2DeadzoneFix.Apply(testFile,patch,()=>true);}catch(IOException){rejected=true;}
 Check(rejected&&File.ReadAllBytes(testFile).SequenceEqual(original),"Running game blocks profile mutation");
 var backup=Ets2DeadzoneFix.Apply(testFile,patch,()=>false);
 Check(File.ReadAllText(testFile)==patch.Updated&&File.ReadAllBytes(backup).SequenceEqual(original)&&File.ReadAllBytes(testFile).Take(3).SequenceEqual(new byte[]{0xef,0xbb,0xbf}),"Atomic ETS2 fix preserves BOM and exact backup bytes");
 rejected=false;try{Ets2DeadzoneFix.Apply(testFile,patch,()=>false);}catch(IOException){rejected=true;}
 Check(rejected,"Stale profile preview cannot overwrite changed file");
 File.AppendAllText(testFile,"changed by game");
 rejected=false;try{Ets2DeadzoneFix.Restore(testFile,backup,patch,()=>false);}catch(IOException){rejected=true;}
 Check(rejected&&File.ReadAllText(testFile).EndsWith("changed by game"),"Undo preserves subsequent profile edits");
 File.WriteAllText(testFile,patch.Updated,new UTF8Encoding(true));
 Ets2DeadzoneFix.Restore(testFile,backup,patch,()=>false);
 Check(File.ReadAllBytes(testFile).SequenceEqual(original)&&File.Exists(backup),"Undo restores exact bytes and keeps the backup");
}
finally { foreach(var f in Directory.EnumerateFiles(testRoot))File.Delete(f);Directory.Delete(testRoot); }
Console.WriteLine($"\n{passed} total checks passed.");

if(OperatingSystem.IsWindows())
{
 var mapName=@"Local\TruckSense-cache-test-"+Guid.NewGuid().ToString("N");
 using var memory=System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(mapName,32768);
 using var view=memory.CreateViewAccessor();
 F(948,25);BitConverter.GetBytes(1UL).CopyTo(packet,8);view.WriteArray(0,packet,0,packet.Length);
 using var reader=new TelemetryReader(mapName);
 var first=reader.Read();var same=reader.Read();
 Check(ReferenceEquals(first,same)&&first.Speed==90,"Unchanged telemetry frame reuses decoded state");
 view.Write(948,30f);view.Write(8,2UL);
 Check(Math.Abs(reader.Read().Speed-108)<.001,"New telemetry timestamp refreshes cached values");
 view.Write(4,(byte)1);Check(reader.Read().Paused,"Pause flag refreshes even when simulation timestamp is frozen");
 Thread.Sleep(3100);Check(reader.Read().Connected,"Paused cached telemetry remains available beyond stale interval");
 view.Write(4,(byte)0);Check(!reader.Read().Connected,"Frozen active telemetry still expires instead of keeping stale forces");
 view.Write(8,3UL);Check(reader.Read().Connected,"Fresh telemetry recovers after stale frame");
}
Console.WriteLine($"\n{passed} final checks passed.");

if (args.Contains("--telemetry") && OperatingSystem.IsWindows())
{
    using var telemetry = new TelemetryReader();
    var before = telemetry.Read();
    Thread.Sleep(3300);
    var after = telemetry.Read();
    Console.WriteLine("Telemetry: " + telemetry.Status);
    Check(before.Connected && after.Connected, "Read installed ETS2 shared memory over freshness interval");
    if (after.Paused) Check(after.Fuel > 0 && after.FuelCapacity > 0, "Paused telemetry retains real fuel values");
}

if (args.Contains("--hardware"))
{
    using var device = new DualSenseController(); device.Scan();
    Console.WriteLine("Hardware: " + device.Status);
    if (!device.Connected) throw new Exception("Hardware test requires a controller.");
    Thread.Sleep(500);
    Check(device.Input != null, "Read real DualSense input reports");
    Console.WriteLine($"Battery: {device.Input?.Battery}%; buttons: {device.Input?.Buttons}");
    // One neutral packet verifies output transport without applying resistance or rumble.
    device.Send(new(45, 70, 90, 0, 0, 0, 0));
    Console.WriteLine("Output: " + device.Status);
    Check(device.Connected, "Write neutral output packet to real DualSense");
    for (var repeat = 0; repeat < 120; repeat++) device.Send(new(45, 70, 90, 0, 0, 0, 0));
    Check(device.LightInitializations == 1, "120 repeated USB updates initialize the lightbar exactly once");
    Check(device.OutputReportsSent == 2, "Identical USB effect frames are coalesced (setup + one state)");
}
