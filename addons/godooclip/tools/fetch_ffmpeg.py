#!/usr/bin/env python3
"""Download the pinned LGPL ffmpeg builds that godooclip copies into playtest exports.

Run it from anywhere; by default it fills addons/godooclip/ffmpeg/<platform>/ next to this script with
ffmpeg (or ffmpeg.exe), LICENSE.txt and NOTICE.txt. The folder gets a .gdignore (Godot neither imports
nor packs it) and a .gitignore (never committed). Brief godooclip section 4.5.

The builds come from BtbN/FFmpeg-Builds: LGPL v3, no GPL parts, with openh264 compiled in. Each download is checked
against the sha256 pinned below. BtbN deletes daily builds after a few weeks and keeps the month-end
ones, so the pin is a month-end build. To move the pin, run with --update <autobuild tag> and paste
what it prints.

Python 3.8+, standard library only.
"""
import argparse
import hashlib
import json
import os
import shutil
import sys
import tarfile
import tempfile
import urllib.request
import zipfile

RELEASE_TAG = "autobuild-2026-11-30-12-45"
VERSION = "n9.1-7-gb19b76de55"
FFMPEG_COMMIT = "b19b76de55"
BUILD_SCRIPTS_COMMIT = "c749f2e6531ef8ff4b83c5babe7af739d5243aa6"
BUILDS = {
    "win64": ("ffmpeg-n9.1-7-gb19b76de55-win64-lgpl-9.1.zip",
              "b6542fbb6d391bab3c52f77210e2403b3804b90241c3099f8497d8f4ca772536", "ffmpeg.exe"),
    "linux64": ("ffmpeg-n9.1-7-gb19b76de55-linux64-lgpl-9.1.tar.xz",
                "bf268ec74d429d326b1aabcce78012d463f383ada0a2d1c438f9343a753cb1d6", "ffmpeg"),
}
DOWNLOAD = "https://github.com/BtbN/FFmpeg-Builds/releases/download/{tag}/{name}"
API = "https://api.github.com/repos/BtbN/FFmpeg-Builds/releases/tags/{tag}"
DEFAULT_DEST = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ffmpeg"))

NOTICE = """\
ffmpeg ({binary}) is FFmpeg {version}, an LGPL build (BtbN/FFmpeg-Builds, release {tag}) with the
H.264 encoder openh264 compiled in. godooclip runs it as a separate program to record playtest clips.

Licence: GNU Lesser General Public License, version 3 (built with --enable-version3); see ffmpeg-LICENSE.txt.
openh264 is under the BSD 2-Clause licence.

Source code:
  FFmpeg:             https://github.com/FFmpeg/FFmpeg/tree/{ffmpeg_commit}
  Build scripts and the sources of the libraries built in:
                      https://github.com/BtbN/FFmpeg-Builds/tree/{scripts_commit}

H.264 patents: openh264's licence covers copyright only. Cisco pays the H.264 patent royalties only for
the openh264 binaries Cisco distributes itself, and this build compiles openh264 from source, so those
royalties do not cover it. This build is meant for playtest builds handed to a small group of testers,
never for a public release.
"""


def sha256_of(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def download(url, target):
    request = urllib.request.Request(url, headers={"User-Agent": "godooclip-fetch-ffmpeg"})
    with urllib.request.urlopen(request) as response, open(target, "wb") as out:
        shutil.copyfileobj(response, out, 1 << 20)


def extract(archive, binary, dest):
    """Copies bin/<binary> and LICENSE.txt out of a BtbN archive into dest. Returns the missing names."""
    wanted = {"bin/" + binary: binary, "LICENSE.txt": "LICENSE.txt"}
    found = set()

    def take(member_name, read):
        # Archive entries look like ffmpeg-<version>-<platform>-lgpl-9.1/bin/ffmpeg.
        inner = member_name.split("/", 1)[1] if "/" in member_name else member_name
        if inner in wanted:
            target = os.path.join(dest, wanted[inner])
            with read() as src, open(target, "wb") as out:
                shutil.copyfileobj(src, out, 1 << 20)
            found.add(inner)

    if archive.endswith(".zip"):
        with zipfile.ZipFile(archive) as z:
            for info in z.infolist():
                if not info.is_dir():
                    take(info.filename, lambda info=info: z.open(info))
    else:
        with tarfile.open(archive, "r:xz") as t:
            for member in t:
                if member.isfile():
                    take(member.name, lambda member=member: t.extractfile(member))
    return sorted(set(wanted) - found)


def fetch(platform, dest, keep_archive=None):
    """Installs one platform. The files are unpacked into a temporary folder next to the final one and
    swapped in only when all of them are written, so a failure or Ctrl-C leaves the previous install
    (or none), never a mix."""
    name, expected, binary = BUILDS[platform]
    folder = os.path.join(dest, platform)
    staging = os.path.join(dest, f".{platform}.partial")
    shutil.rmtree(staging, ignore_errors=True)
    try:
        os.makedirs(staging)
        with tempfile.TemporaryDirectory() as tmp:
            archive = keep_archive or os.path.join(tmp, name)
            if not os.path.exists(archive):
                print(f"{platform}: downloading {name}")
                download(DOWNLOAD.format(tag=RELEASE_TAG, name=name), archive)
            actual = sha256_of(archive)
            if actual != expected:
                raise SystemExit(f"{platform}: checksum mismatch for {name}: expected {expected}, got {actual}. "
                                 "Nothing was installed.")
            missing = extract(archive, binary, staging)
            if missing:
                raise SystemExit(f"{platform}: {name} lacks {', '.join(missing)}. Nothing was installed.")
        if platform == "linux64" and os.name != "nt":
            os.chmod(os.path.join(staging, binary), 0o755)
        with open(os.path.join(staging, "NOTICE.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(NOTICE.format(binary=binary, version=VERSION, tag=RELEASE_TAG,
                                  ffmpeg_commit=FFMPEG_COMMIT, scripts_commit=BUILD_SCRIPTS_COMMIT))
        old = os.path.join(dest, f".{platform}.old")
        shutil.rmtree(old, ignore_errors=True)
        if os.path.exists(folder):
            os.rename(folder, old)
        os.rename(staging, folder)
        shutil.rmtree(old, ignore_errors=True)
    finally:
        shutil.rmtree(staging, ignore_errors=True)
    print(f"{platform}: {os.path.join(folder, binary)} ({os.path.getsize(os.path.join(folder, binary)) / 1e6:.1f} MB)")


def mark_folder(dest):
    os.makedirs(dest, exist_ok=True)
    # .gdignore: Godot skips the folder (no import, not packed). .gitignore: never committed.
    for name, text in ((".gdignore", ""), (".gitignore", "*\n")):
        path = os.path.join(dest, name)
        if not os.path.exists(path):
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(text)


def print_update(tag):
    request = urllib.request.Request(API.format(tag=tag), headers={"User-Agent": "godooclip-fetch-ffmpeg"})
    with urllib.request.urlopen(request) as response:
        release = json.load(response)
    print(f'RELEASE_TAG = "{tag}"')
    for asset in release["assets"]:
        n = asset["name"]
        for platform, suffix in (("win64", "-win64-lgpl-"), ("linux64", "-linux64-lgpl-")):
            if suffix in n and "shared" not in n and n.startswith("ffmpeg-n"):
                print(f'{platform}: {n} {asset.get("digest", "(no digest; download and hash it)")}')
    print("Also set VERSION, FFMPEG_COMMIT and BUILD_SCRIPTS_COMMIT (the tag's commit in BtbN/FFmpeg-Builds).")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("platforms", nargs="*", metavar="PLATFORM", help="win64, linux64 (default: both)")
    parser.add_argument("--dest", default=DEFAULT_DEST, help=f"target folder (default: {DEFAULT_DEST})")
    parser.add_argument("--archive", help="use this already downloaded archive (one platform only)")
    parser.add_argument("--update", metavar="TAG", help="print the pins for another BtbN autobuild tag and exit")
    args = parser.parse_args(argv)
    if args.update:
        print_update(args.update)
        return 0
    platforms = args.platforms or list(BUILDS)
    unknown = [p for p in platforms if p not in BUILDS]
    if unknown:
        parser.error(f"unknown platform {', '.join(unknown)}; choose from {', '.join(BUILDS)}")
    if args.archive and len(platforms) != 1:
        parser.error("--archive needs exactly one platform")
    mark_folder(args.dest)
    for platform in platforms:
        fetch(platform, args.dest, args.archive)
    return 0


if __name__ == "__main__":
    sys.exit(main())
