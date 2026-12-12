# Changelog

## 0.5.0 — 2026-12-12

- Fixed controller view rendered from the licensed GLB. No model dragging, zooming, moving controls or WebView/3D process during normal use.
- Browser runtime dependency removed from the app. The original GLB, Three.js source and optional render tool remain available in the source release to reproduce the image.
- Speed gauge renders only while its target changes, with interpolation capped at 30 fps. Rendering suspends on hidden pages and minimized windows.
- UI refresh capped at 10 Hz; the drift test retains 30 Hz sampling. Hardware effects continue at 30 Hz independently of window visibility.
- Unchanged progress values no longer restart animation clocks. Hidden pages skip plotting and formatting work.
- Telemetry reuses decoded frames when the simulation timestamp is unchanged, checks pause/active flags separately, and backs off missing-plugin retries to once per second.
- HID input parsing reuses button labels and buffers instead of allocating repeated arrays and lists per packet.
- Additional regression coverage for telemetry caching, pause, stale frames and recovery.

## 0.4.0

- Directional player-LED sweeps and center-out hazard sweep, synchronized with ETS2 blink phases.
- Resting stick-drift test, per-axis deadzone suggestions, filtered preview, and optional ETS2 profile patch with backup and undo.

## 0.3.0

- Locally bundled interactive GLB model, icon-based dashboard and compact visual metrics.

## 0.2.0

- Deep-black native shell and revised instruments; recurring LED initialization/fade bug fixed.

## 0.1.0

- Initial Windows preview with ETS2 telemetry, USB/Bluetooth HID report generation and DualSense effect profiles.
