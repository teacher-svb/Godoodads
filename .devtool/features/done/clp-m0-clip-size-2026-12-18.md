---
id: "clp-m0-clip-size-2026-12-18"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T16:40:00.000Z"
modified: "2026-12-18T16:40:00.000Z"
completedAt: "2026-12-18T16:40:00.000Z"
labels: ["v1.0.0", "m0", "runtime", "performance"]
order: "c2a"
---
# CLP M0: smaller clips (20 fps, 854×480, CRF 28)

Board decision of 2026-12-18 after re-encoding the demo clip (30.9 s, 9.3 MB at 30 fps 960×540 ultrafast). The variants: 20 fps 854×480 gave 62% of the size; with CRF 28, 45%; with CRF 28 and superfast, 26%. HUD text stayed readable at 768×432 with CRF 28.

- Defaults: `godooclip/fps` 30 → **20**, `godooclip/clip_size` 960×540 → **854×480** (`ClipSettings`, used by the plugin and the recorder).
- x264: **`-crf 28`** (was the default 23).
- openh264: bitrate 4 Mbit/s → **1 Mbit/s**. At 4M every 30 s clip is ~15 MB whatever the size. To check with a real build in M3.
- Brief §3, §4.1 and §5 updated. Fewer readbacks per second also lowers the GC cost measured in `clp-m0-measure`.
- Measure in the demo (`measure.sh`): clip size, ffmpeg CPU, frame cost. Measure superfast against ultrafast for ffmpeg CPU; the board picks the preset.

**Acceptance:**
- Core tests cover the new arguments and defaults.
- A 40 s demo run gives an h264 854×480 clip at 20 fps, 28–32 s, smaller than the 10.2 MB of `clp-m0-measure`.
- ffmpeg CPU and frame cost measured, superfast vs ultrafast, numbers in the Result.

## Result (2026-12-18)

**Changed:** `ClipSettings` defaults 20 fps and 854×480. x264 `-crf 28`; openh264 `-b:v 1M`. Brief §3, §4.1, §4.2 and §5 updated. Tests: `DefaultsAreTwentyFpsAt854x480`, plus `-crf 28` and `-b:v 1M` asserted (Clip tests 43 passed). The plugin and the recorder take the new defaults; `project.godot` stores no godooclip values.

**Measured** (`measure.sh`, same setup as `clp-m0-measure`: 1920×1080, 1500 cubes, uncapped):

| | before (30 fps, 960×540, CRF 23) | now, ultrafast (3 runs) | superfast (2 runs, temporary build) |
|---|---|---|---|
| Clip, 40 s run | 10.2 MB, 30.87 s | **4.99 MB**, 30.85 s, 20 fps, 854×480 | **3.08 MB**, 30.85 s |
| ffmpeg cores | 0.20 | 0.118 | 0.133 |
| ffmpeg peak RSS | 91 MB | 86 MB | 89 MB |
| Frame median / p95 / p99 (ms) | 0.92 / 1.61 / 2.66 | 0.91 / 1.48 / 2.30 | 0.91 / 1.50 / 2.35 |
| GCs per 20 s | ~85 | ~69 | ~70 |

Baseline without recorder: median 0.80, p99 1.50. Game-side cost is now +0.11 ms median and +0.8 ms p99. The clip plays at 20/1 fps and decodes without warnings.

**Superfast:** 38% smaller than ultrafast for +13% ffmpeg CPU (0.015 cores) and no change in frame time. The demo scene is easy to encode; the research's hard test pattern cost veryfast 1.5–2× the CPU of ultrafast at 720p. **Board decision (2026-12-18): superfast.** `FfmpegArgs` uses it, and the test asserts `-preset superfast`.

**Not verified:** openh264 at 1 Mbit/s (M3).

After the switch: Core tests 688 passed, build without warnings. The superfast numbers above came from a build with the same arguments.
