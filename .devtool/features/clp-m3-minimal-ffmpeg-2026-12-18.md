---
id: "clp-m3-minimal-ffmpeg-2026-12-18"
status: "todo"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T22:05:02.000Z"
modified: "2026-12-18T22:26:47.000Z"
completedAt: null
labels: ["v1.0.0", "m3", "distribution", "infra"]
order: "c62"
---
# CLP M3: our own minimal ffmpeg build

Found in `clp-m3-export-ffmpeg`: the pinned BtbN LGPL builds are static builds with every library, so `ffmpeg.exe` is 138 MB and `ffmpeg` 146 MB. Every playtest build grows by that.

godooclip needs only a few parts of ffmpeg:
- the rawvideo and f32le inputs over pipes;
- the libopenh264 encoder, and the native AAC encoder;
- the mpegts and mp4 muxers, and the mpegts demuxer;
- `-encoders` for the probe.

A build with `--disable-everything` plus those parts would likely be a few MB.

Options:
- Build it ourselves in CI (Linux and a Windows cross-compile), and keep the build script in the repo. The LGPL then asks us to offer the source.
- Use BtbN's `-shared` variant and ship only the DLLs needed. It is likely still large, because the libraries are linked as a whole.

Measure the size, the encode CPU and the startup time against the BtbN build.

## Pulled into M3 (board decision 2026-12-18)
*(Was the backlog idea `clp-idea-small-ffmpeg`.)* The stern-reviewer of `clp-m3-export-ffmpeg` found a licence problem in the BtbN build, and it can't be fixed there.
- **The problem:** the BtbN build links about 60 third-party libraries in statically. Their BSD, MIT and Apache licences need their notices with every binary copy, and LGPL v3 needs the GPL v3 text. BtbN's archive holds only FFmpeg's own `LICENSE.txt`.
- **The decision:** the board chose our own minimal build over collecting every notice. Its licences shrink to FFmpeg (LGPL v3 plus the GPL v3 text) and openh264 (BSD-2-Clause), which we can list completely.

**Scope (to plan):**
- **Build:** a reproducible build of ffmpeg 9.1 with `--disable-everything` plus what godooclip uses, and openh264 from source. It targets Linux x86_64, and Windows x86_64 by cross-compiling.
- **Distribution:** where the binaries come from. Either a GitHub Release asset of this repo that the fetch script pins by sha256, or a local build script.
- **Fetch script:** `fetch_ffmpeg.py` switches to the new source.
- **Notices:**
  - The export ships ffmpeg-LICENSE (LGPL v3 + GPL v3), the openh264 licence with its copyright line, and NOTICE (source links for exactly what was built).
  - Offering the source is easy, because the build script and the pinned sources are public.

**Acceptance:**
- The binaries are a few MB.
- `-encoders` lists libopenh264 and aac.
- A playtest export records with them on Linux, and on Windows if possible.
- The notices list every library built in.
