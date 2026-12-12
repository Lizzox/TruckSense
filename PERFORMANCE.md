# Performance — 0.5.0 Preview

Measured locally on Windows x64 on 2026-12-12, with 12 logical CPUs. These are short observations, not hardware-independent guarantees or a controlled driving benchmark.

| Metric | 0.4 portable | 0.5 portable |
| --- | ---: | ---: |
| CPU, percentage of whole machine | 14.29% | 2.20% |
| Sum of process working sets | 557.25 MiB | 148.10 MiB |
| Sum of private memory | 339.55 MiB | 102.57 MiB |
| Process count | 7 | 1 |

Each sample measures total process CPU time across approximately 10 seconds after startup, including child processes. CPU is divided by elapsed time and the machine's 12 logical CPUs. Working sets can count shared pages more than once; private memory is reported separately. Both process trees remained stable. ETS2 was open; workload and OS scheduling may vary between samples. A separate framework-dependent 0.5 sample measured 0.40% CPU and 139.16 MiB working set. Use the portable figures above for the distributed build.

The model is a fixed 986×606 PNG rendered from the licensed real GLB, with no orbit, drag, zoom or animated controls. The app does not load WebView2, JavaScript or WebGL. Original model and optional render tool remain in source.

The gauge draws at up to 30 FPS only while changing. Standard UI refresh is 10 Hz; drift measurement and controller output remain at 30 Hz. Unchanged HID reports are deduplicated. Minimized windows suspend ordinary visual updates; a running drift measurement continues. Telemetry is decoded only for changed frames, and unavailable shared memory is retried once per second.

Live driving, Bluetooth, drift measurements and LED output have different workloads. GPU utilization, battery drain and long-duration memory behavior were not benchmarked. See VALIDATION.md for functional coverage and hardware limits.
