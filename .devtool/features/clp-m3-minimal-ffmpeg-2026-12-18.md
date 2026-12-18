---
id: "clp-idea-small-ffmpeg-2026-12-18"
status: "backlog"
priority: "low"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T22:05:02.000Z"
modified: "2026-12-18T22:05:02.000Z"
completedAt: null
labels: ["v2.0.0", "distribution", "idea"]
order: "z9"
---
# CLP idea: a smaller ffmpeg for playtest builds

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
