#!/usr/bin/env python3
"""godooclip sync check (brief godooclip §4.3, §8): audio/video offsets in a clip of the demo's --sync-test.

Usage: sync_analyze.py clip.mp4

The demo shows a white full-screen flash and starts a 1 kHz beep in the same frame every 1.5 s. This finds
the flash onsets (the first frame whose mean luma jumps) and the beep onsets (the first sample above a
threshold after a quiet stretch), pairs them, and prints each offset (audio minus video, ms), the mean, the
largest |offset| and the drift (slope of the offset over the clip, ms per 10 s).

The video onset is quantised to frames: the flash appears in the first frame captured after the event, so the
video onset lies 0 to 1 frame after the true event and the offset reads 0 to 1 frame too early on average.
Needs ffmpeg and ffprobe on PATH, and numpy.
"""
import re
import subprocess
import sys

import numpy as np

RATE = 44100


def flash_onsets(path):
    out = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", path, "-vf",
         "signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-", "-an", "-f", "null", "-"],
        capture_output=True, text=True, check=True).stdout
    times, luma = [], []
    for line in out.splitlines():
        m = re.search(r"pts_time:([0-9.]+)", line)
        if m:
            times.append(float(m.group(1)))
        m = re.search(r"YAVG=([0-9.]+)", line)
        if m:
            luma.append(float(m.group(1)))
    times, luma = np.array(times), np.array(luma)
    threshold = (np.median(luma) + luma.max()) / 2
    bright = luma > threshold
    return [times[i] for i in range(1, len(bright)) if bright[i] and not bright[i - 1]]


def beep_onsets(path):
    raw = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-loglevel", "error", "-i", path, "-vn", "-ac", "1",
         "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    x = np.abs(np.frombuffer(raw, dtype=np.float32))
    if len(x) == 0:
        return []
    threshold = 0.25 * x.max()
    loud = np.flatnonzero(x > threshold)
    onsets, last = [], -RATE
    for i in loud:
        if i - last > 0.3 * RATE:  # a new beep after at least 300 ms without one
            onsets.append(i / RATE)
        last = i
    return onsets


def main():
    path = sys.argv[1]
    video, audio = flash_onsets(path), beep_onsets(path)
    pairs = []
    for v in video:
        nearest = min(audio, key=lambda a: abs(a - v), default=None)
        if nearest is not None and abs(nearest - v) < 0.5:
            pairs.append((v, (nearest - v) * 1000))
    print(f"flashes={len(video)} beeps={len(audio)} pairs={len(pairs)}")
    if not pairs:
        sys.exit(1)
    for v, off in pairs:
        print(f"  t={v:6.2f} s  offset={off:+7.1f} ms")
    t = np.array([p[0] for p in pairs])
    off = np.array([p[1] for p in pairs])
    slope = np.polyfit(t, off, 1)[0] * 10 if len(pairs) > 1 else 0.0
    print(f"mean={off.mean():+.1f} ms  max_abs={np.abs(off).max():.1f} ms  sd={off.std():.1f} ms  "
          f"drift={slope:+.1f} ms/10s")


if __name__ == "__main__":
    main()
