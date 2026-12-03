# SCRUM-27 – Performance Testing

Performance testing was performed for **Resort Empire** to verify smooth gameplay on mobile devices. The task focused on the island view, active guest waves, UI updates, and visual guest movement.

The required average frame rate was **at least 30 FPS**. The submitted measurements show that this requirement was met on the tested Android device.

## Project Information

- **Project:** Resort Empire
- **Team:** LIZO Project
- **Game Engine:** Unity 6.3 LTS (6000.3.26f1)
- **Task:** SCRUM-27
- **Target Platform:** Android
- **Test Device:** HONOR 400 Lite (ABR-NX1), Android 16, 8 GB RAM
- **Test Dates:** December 2–3, 2026

## Implemented Optimizations

The following changes were made to reduce unnecessary processing during gameplay.

- `WaveNeedsPanel.cs` updates the displayed values and states only when the underlying data changes. This reduces unnecessary UI rebuilds.
- `ServiceLoadMonitor.cs` reuses references to building data instead of repeatedly searching for buildings during updates.
- `FrameRateSettings.cs` sets a target frame rate of 60 FPS on mobile devices.

The target frame rate is a configuration setting and does not guarantee actual performance.

## Unity Profiler – Before and After Optimization

The initial measurements were taken in Unity Play Mode on a Mac with an Apple M4 chip. The test used `IsometricSetupScene`, Wave 8, five buildings, four assigned Workers, and up to 12 visual guests. Each capture contained 300 frames.

The game was tested without the rendered game window. These results show CPU and UI processing costs, not the complete rendering performance of the mobile build.

| Measured Area | Before (Median) | After (Median) |
|---|---:|---:|
| Scripts in `Update` | 0.686 ms | 0.069 ms |
| Scripts in `LateUpdate` | 0.082 ms | 0.093 ms |
| Canvas UI updates | 1.365 ms | 0.039 ms |
| **Combined measured categories** | **2.13 ms** | **0.20 ms** |
| `WaveNeedsPanel.Update` | 0.611 ms | 0.006 ms |
| `Canvas.SendWillRenderCanvases` | 1.050 ms | 0.022 ms |

The combined median processing time of the three main categories decreased by approximately **91%**. The member's profiling summary also reports a reduction in game-related memory allocations from approximately 2,030 to 110 bytes per frame.

## Physical Device Testing

Testing was performed on **HONOR 400 Lite** with Android 16. The normal Android build used ARM64 and IL2CPP and included the optimizations from SCRUM-27 and visual guests from SCRUM-32.

The game ran directly on the phone. Frame timing data was collected using Android `adb` and `dumpsys SurfaceFlinger --latency`.

### Normal Android Build

- **Build:** `ResortEmpire-test-v2.apk`
- **Test Date:** December 2, 2026
- **Target Frame Rate:** 60 FPS

| Test Scenario | Duration | Frames | Reported Average FPS | Longest Frame |
|---|---:|---:|---:|---:|
| Island view without an active wave | 12 s | 720 | 60.1 | 24.9 ms |
| Wave 1 with a Drinks bottleneck and Worker reassignment | 30 s | 1,804 | 60.1 | 33.2 ms |
| Wave 2 before Sudden Rush | 40 s | 2,403 | 60.1 | 25.0 ms |

The reported averages were above the required 30 FPS. No frame longer than approximately 33.4 ms was reported in these captured intervals.

The Wave 2 measurement ended before Sudden Rush, so it does not establish the frame rate during the rush itself.

### Unity Profiler on Android

Additional measurements were recorded on the same physical phone using a development build with Unity Profiler enabled.

- **Build:** `ResortEmpire-profiler-after.apk`
- **Test Date:** December 3, 2026
- **Capture Size:** Approximately 2,000 frames per scenario

| Test Scenario | Reported Average FPS | Median Frame Time | 95th Percentile | Longest Frame |
|---|---:|---:|---:|---:|
| Island view without an active wave | 58.7 | 16.8 ms | 20.1 ms | 31.6 ms |
| Wave 1 including wave initialization | 58.9 | 16.7 ms | 19.9 ms | 177.4 ms* |

The profiler results show that both scenarios maintained an average above 30 FPS. Profiling and the development build may introduce additional performance overhead.

The measured median processing times of selected systems were:

| System | Island View | Active Wave |
|---|---:|---:|
| `BehaviourUpdate` | 0.30 ms | 0.39 ms |
| `WaveNeedsPanel` | 0.004 ms | 0.009 ms |
| `GuestArrivalVisuals` | 0.001 ms | 0.022 ms |
| `SendWillRenderCanvases` | 0.040 ms | 0.055 ms |

*The member's written profiling report lists a longest frame of 177.4 ms, while the provided `fps_profiler_wave.json` summary lists 182.8 ms. The two values have not been independently reconciled. Both indicate a brief performance spike at wave initialization.*

## Functional and Integration Testing

The team performed regression testing after integrating the optimizations. The following scenarios passed:

- Guest Needs Panel updates during active waves.
- Worker bottleneck detection and Worker reassignment.
- Sudden Rush and additional guest needs.
- Pause and Resume behavior.
- Save and Load during an active wave.
- Correct UI updates when moving to the next wave.

No functional regressions were observed in the tested scenarios.

## Known Limitations

One noticeable frame-time spike was reported when the Guest Needs Panel first appeared at the start of Wave 1 in the profiled Android build. The member associated the spike with the initial UI rebuild. The normal Android build was measured after the wave had already started, so the available results do not confirm whether the same spike occurs there.

Mobile performance was measured on one physical Android device. The results do not guarantee identical performance on all supported devices.

The submitted JSON files contain measurement summaries rather than the complete frame-by-frame timing series. Large Unity Profiler RAW captures are not included in the repository documentation due to their size.

## Test Results

| Requirement | Result |
|---|---|
| Performance optimizations implemented | PASS |
| Regression tests after optimization | PASS |
| Unity Profiler measurements before and after optimization | PASS |
| Performance tested on a physical Android device | PASS |
| Average frame rate of at least 30 FPS | PASS |
| Initial wave UI performance spike | Recorded for future review |

## Conclusion

SCRUM-27 meets the required **average frame rate of at least 30 FPS** according to the submitted measurements from HONOR 400 Lite. Both the normal Android build and the profiled development build recorded average frame rates close to 60 FPS in the tested scenarios.

The optimizations reduced unnecessary script processing and UI updates without introducing observed gameplay regressions. The short frame-time spike during initial wave UI setup remains a known finding for possible future optimization.

## Supporting Files

The `evidence` directory contains the following files:

- `fps_v2_idle.json` – summary of the normal Android build during the island view.
- `fps_v2_wave1.json` – summary of the normal Android build during Wave 1.
- `fps_v2_wave2.json` – summary of the normal Android build during Wave 2.
- `fps_profiler_idle.json` – summary of the Unity Profiler capture on the Android phone during the island view.
- `fps_profiler_wave.json` – summary of the Unity Profiler capture on the Android phone during Wave 1.
- `profiler_aktivna-vlna.jpg` – supporting screenshot from the profiled mobile session.
- `11_wave_mid.jpg` – supporting screenshot from gameplay on the mobile device.

The original binary Profiler captures and larger screenshot collections were excluded to keep the repository lightweight.
