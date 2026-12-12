# Validation — 2026-12-12

## 0.5 optimization checks

Windows x64, .NET SDK 8.0.428: **58/58 checks passed**. Six new isolated shared-memory tests verify cache reuse, fresh timestamps, frozen pause timestamps, paused-frame retention, stale active-frame expiry and recovery. No user/game shared memory was modified by these tests.

Static asset validation passed: PNG, 986×606, 152,142 bytes; original GLB structure and upstream hash also pass. Release build and self-contained Windows x64 publish succeeded. Process-tree measurements show one TruckSense process with no WebView2 children. See PERFORMANCE.md for observed portable-build numbers and measurement limits. Hardware effect quality has not been revalidated in a moving truck for 0.5.

## Automated checks

The console regression runner checks known SCS binary offsets and unit conversions, invalid plugin/game identifiers, nonfinite floats, no-game and paused force release, global stop priority, directional and hazard LEDs, USB output offsets, adaptive trigger zone masks, Bluetooth sequence wrapping and CRC32 against an independent implementation.

Command: `dotnet run --project tests/TruckSense.Tests -c Release`

Result in 0.4: **52/52 checks passed** on Windows x64, .NET SDK 8.0.428. This includes the earlier 24 checks plus directional/center-out sweeps, real blink-edge phase resets, five-bit LED masks with instant transition, synthetic quiet/bias/jitter/spike/movement measurements, deadzone preview, verified ETS2 axis mapping, backup/BOM preservation, running-game and stale-file rejection, and exact undo.

The new profile-write tests use disposable fixture files only. No user ETS2 profile was changed during development. A brief resting test cannot identify the hardware cause or validate full-range/recentering behavior. The animated physical LED sequence has not been visually confirmed in this version; protocol transport was hardware-tested previously.

3D asset validation passed: glTF 2.0, **81 meshes / 104,240 triangles / 7 embedded textures / 20 control groups**. The source GLB hash matches its attributed upstream copy. Local 3D rendering was observed in the running native app in 0.3; its final visual interaction check was stopped by the user. No new automated desktop input was used while implementing 0.4.

## Hardware checks

Standard Sony DualSense, USB, VID 054C / PID 0CE6:

- Device detection and live HID input: passed.
- Neutral output report transmission without trigger resistance or rumble: passed.
- Windows descriptor-sized USB output: verified. A raw padded 63-byte report is resized to the descriptor's report size before Windows transport.
- Input monitor visibly updates sticks, triggers, raw gyro and buttons.
- 0.2 USB regression: 120 identical frames result in exactly one lightbar initialization and two transmitted packets (initialization + state). Both checks passed on the physical DualSense.

These checks establish transport and parsing. They do not prove subjective haptic quality. Bluetooth and Edge hardware were not tested. No claim is made that every DualSense function is supported.

## ETS2 and UI checks

- Installed SCS shared memory detected with plugin revision 12 and ETS2 game identifier 1.
- Live memory contains SDK-active and paused flags, gear and fuel data.
- The simulation timestamp freezes while paused; the reader preserves paused values without applying forces.
- A separate live-memory test read current ETS2 frames successfully across the freshness interval.
- Dashboard, simulated drive and controller page were inspected in the running native application.
- Navigation fades, interpolated speed gauge and live stick visualization implemented.
- 0.2: native title frame removed using WindowChrome; integrated maximize control verified in the running app. Dashboard inspected with live ETS2 data and physical controller input. New controls use time-based interpolation and preserve instrument aspect ratios.

Driving effects in a moving ETS2 truck remain to be verified by a user. Another controller-effect app may contend for HID outputs; close competing output apps when evaluating TruckSense.

## Reference

SCS layout: RenCloud/scs-sdk-plugin commit `d7216cb16c178be34feb04d9d6f67dd8e71ab8de`, `scs-telemetry/inc/scs-telemetry-common.hpp`, revision 12.

Sony report framing: public DualSense protocol documentation and Linux `hid-playstation.c`. No Linux driver source is bundled.
