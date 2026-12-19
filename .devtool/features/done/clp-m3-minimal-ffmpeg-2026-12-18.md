---
id: "clp-m3-minimal-ffmpeg-2026-12-18"
status: "done"
priority: "high"
assignee: "claude"
epic: "godooclip"
dueDate: null
created: "2026-12-18T22:05:02.000Z"
modified: "2026-12-19T00:50:29.000Z"
completedAt: "2026-12-19T00:50:29.000Z"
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

## Plan (approved 2026-12-18)
**Reuse:** `fetch_ffmpeg.py` (pins, sha256, atomic install); `GodooclipExportPlugin`/`ExportChoice`, unchanged; `release-addon.yml` as the model for the workflow.
- **Build script** `addons/godooclip/tools/ffmpeg-build/build.sh`, run in a pinned Docker image (Debian stable with mingw-w64 and nasm):
  - Pinned sources: FFmpeg 9.1 and openh264 v2.7.0, each checked by sha256.
  - ffmpeg is built with `--disable-everything` and only godooclip's parts: pipe and file; rawvideo and pcm_f32le; mpegts; libopenh264 and aac; the mp4 muxer; the h264 and aac parsers and bsfs; scale, format, aformat, aresample and null/anull.
  - Targets: linux64 (glibc, static libstdc++) and win64 (mingw, static).
  - Output per platform: `ffmpeg(.exe)`, LICENSE.txt (LGPL v3 + GPL v3 + openh264 BSD-2; on win64 also the mingw-w64 runtime and winpthreads) and NOTICE.txt.
- **Workflow** `.github/workflows/build-ffmpeg.yml`: on tag `godooclip-ffmpeg-9.1-1`, it builds both and uploads the archives and SHA256SUMS to a GitHub Release. The tag avoids `-v<digit>`, so `release-addon.yml` doesn't fire. The push needs the board's go-ahead.
- **Fetch script:** pins that release's assets; `--build` runs the Docker build locally.
- **Checks:**
  - Local build: size and encoders.
  - Wine: godooclip's exact commands.
  - A nested-kwin demo report, and a 4.8 playtest export.
- **Docs:** README, brief §4.5/§6.6, CHANGELOG.

## Result
**Built:**
- **`addons/godooclip/tools/ffmpeg-build/`:**
  - `build.sh` runs inside the container, and `run.sh` starts it with Docker as the current user.
  - Two images, pinned by digest:
    - `Dockerfile.linux64`: manylinux_2_28 (AlmaLinux 8, glibc 2.28, GCC 14).
    - `Dockerfile.win64`: Debian 13 with mingw-w64, the win32 thread model.
  - *(Changed from the plan, which had one Debian image:)*
    - Debian 13 (trixie) gave a Linux binary that needs glibc 2.35, more than Godot's own export template needs (2.34; 4.7.2 needs 2.28).
    - Debian 11 (bullseye) is past end of life, and its security archive no longer serves packages.
  - **Sources:** FFmpeg 9.1 and openh264 2.7.0, pinned by sha256. The FFmpeg tarball's GPG signature checked out against the FFmpeg release key (FCF9…58D8).
  - **Configure:** as planned, `--disable-everything --disable-autodetect --enable-version3` plus only the parts godooclip uses.
    - Linux: libstdc++ and libgcc are linked in statically. Configure's own checks link with gcc, so `-lstdc++` is passed explicitly there.
    - Windows: `--pkg-config=pkg-config`, because configure looks for `x86_64-w64-mingw32-pkg-config`, which isn't installed.
  - **LICENSE.txt:**
    - FFmpeg's LGPL v3 and GPL v3, and openh264's BSD-2.
    - *Added:* the headers of every compiled FFmpeg file under other terms, found from the object files: `faandct.c`, `jfdctfst.c`, `jfdctint_template.c`, `jrevdct.c`, `avsscanf.c`, `fixed_dsp.c`, `mathematics.c`, `uuid.c` and `x86inc.asm` (ISC). Plus the IJG credit that FFmpeg's `LICENSE.md` asks for.
    - The GCC runtime exception; on Windows the mingw-w64 runtime notices.
    - openh264's only other-licence header (`msa_macros.h`) is MIPS-only and not compiled.
  - **NOTICE.txt:** the versions, the source URLs with sha256, the build-script tag, the configure line and the patent note.
- **`.github/workflows/build-ffmpeg.yml`:**
  - It runs on tag `godooclip-ffmpeg-*`, after checking that the tag matches `build.sh`'s `BUILD_ID`.
  - It builds both platforms and publishes the archives and SHA256SUMS with `--latest=false`. It is skipped on Forgejo, like `release-addon.yml`.
- **`fetch_ffmpeg.py`:**
  - It pins `godooclip-ffmpeg-9.1-1` by the sha256 of the local builds. Both builds are reproducible, so CI should give the same archives.
  - It installs NOTICE.txt from the archive instead of writing one.
  - New: `--build` builds locally (Docker) and installs without the pin check. `--update` reads this repo's release.
- **Docs:** README (sizes, `--build`, licences), CHANGELOG, brief §4.5.

**Checks:**
- **Size:**
  - `ffmpeg` is **6.2 MB**: glibc 2.28 symbols only, and `ldd` shows libc, libm and libpthread only.
  - `ffmpeg.exe` is **6.4 MB**: it imports kernel32, msvcrt, shell32 and bcrypt only.
  - The archives are about 2 MB. BtbN's binaries were 146 and 138 MB.
- **Reproducible:** two builds of each platform gave the same sha256 (linux64 `973f…fdd`, win64 `6f96…4eb`).
- **`-encoders`:** libopenh264 and aac are listed on Linux, and on Windows under Wine.
- **godooclip's exact commands** (`FfmpegArgs.Build`, `BuildMux`, `BuildRemux`), on Linux and on Windows under Wine:
  - Each command exited 0.
  - The `.mp4` holds h264 Constrained Baseline 854×480, 5.0 s, plus aac LC 5.0 s. The remux `.mp4` holds the video only.
- **Playtest export** (Godot 4.8, the project copy, nested kwin):
  - The folder holds `ffmpeg` (6.2 MB, executable) and both notices.
  - `report … Ok`; the clip is h264 Constrained Baseline at 709 kbit/s, plus aac.
- **Gates:** Core 744; gdUnit4 `~Clip` 11; script tests 7 (one new: `--build` archives skip the pin); build without warnings.

**Needs the board:**
- **Push the tag `godooclip-ffmpeg-9.1-1`** (the workflow builds and publishes), then check that the release's SHA256SUMS match the pins.
  - Until then, `fetch_ffmpeg.py` without `--build` fails: the release doesn't exist yet.
  - Pushing the tag first also needs this card's files committed and pushed to GitHub.

**Not verified:**
- A real Windows machine (SmartScreen, Defender).
- The workflow itself; it runs only on GitHub.
- shellcheck: not installed here.

## Review (stern-reviewer, 2026-12-19, on commit 2606345)
**Verdict: approve**, with two minor findings, both fixed:
1. **Only the base images were pinned.** The packages, including the mingw compilers, came from the live Debian archive, so a fresh CI image could differ and publish archives that don't match the pins. The workflow also never compared them.
   - `Dockerfile.win64` now installs from snapshot.debian.org `20261218T000000Z`, with every compiler package pinned by version. `Dockerfile.linux64` pins nasm (`2.15.03-3.el8`); its GCC toolset is part of the pinned image.
   - The workflow has a new step, "Check the archives against fetch_ffmpeg.py's pins", which fails before publishing on any mismatch. Tested locally: it passes on matching sums and exits 1 on a tampered sum.
   - Both images were rebuilt with `--no-cache`: the binaries are byte-identical to the earlier build.
2. **The configure line in NOTICE.txt** lost its quoting. It is now printed with `printf %q`.
   - New pins, since only NOTICE.txt changed: linux64 `a81fe96f…065b`, win64 `4f693281…4bd1`. Reinstalled locally through the script; script tests 7 of 7.

**Noted, not changed:** `adler32.c` (zlib licence) is compiled in but not listed. The zlib licence asks for the notice only in source distributions.

**Board decisions (2026-12-19):**
- Keep bundling ffmpeg: testers install nothing.
- Keep the PATH fallback after the setting and the copy next to the executable.

## Published (2026-12-19)
- **Merge:** `godooclip-m0` was merged into `main` on board request (merge commit `5ffa73e`, after updating `main` from `origin/main`). `main` itself is not pushed.
- **Tag:** `godooclip-ffmpeg-9.1-1` is on `5ffa73e` and was pushed to origin, then mirrored to GitHub.
- **Workflow** *Build godooclip ffmpeg* (run 50406558010): **success**.
  - "Check the archives against fetch_ffmpeg.py's pins" passed, so the CI archives match the local builds byte for byte.
  - Release "godooclip ffmpeg 9.1-1": linux64 1.97 MB, win64 1.99 MB, SHA256SUMS. The latest release is still `godooflip-v1.0.2`.
- **Plain `fetch_ffmpeg.py` from the release:** both platforms installed, and the Linux binary is identical to the local build.

## Superseded (2026-12-19)
The board chose its own MJPEG `.avi` without ffmpeg, because the GitHub ffmpeg release was taken down over hosting concerns. `clp-m3-remove-ffmpeg-2026-12-19` removes this work, except the feature-tag gate. The Windows check is no longer needed.

**Closed 2026-12-19 (board):** superseded. godooclip 1.0.0 shipped without ffmpeg (`clp-m3-remove-ffmpeg`, tag `godooclip-v1.0.0`); the work here stays in git history.
