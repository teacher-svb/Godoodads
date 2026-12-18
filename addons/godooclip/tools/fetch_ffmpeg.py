#!/usr/bin/env python3
"""Download the pinned ffmpeg builds that godooclip copies into playtest exports.

Run it from anywhere; by default it fills addons/godooclip/ffmpeg/<platform>/ next to this script with
ffmpeg (or ffmpeg.exe), LICENSE.txt and NOTICE.txt. The folder gets a .gdignore (Godot neither imports
nor packs it) and a .gitignore (never committed). Brief godooclip section 4.5.

The builds are godooclip's own minimal ffmpeg: FFmpeg with only the parts godooclip uses, plus openh264,
built by tools/ffmpeg-build/ and published as a GitHub Release of the Godoodads repository. Each
download is checked against the sha256 pinned below. --build builds them locally with Docker instead.

Python 3.8+, standard library only.
"""
import argparse
import glob
import hashlib
import json
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
import zipfile

BUILD_ID = "9.1-1"
RELEASE_TAG = "godooclip-ffmpeg-" + BUILD_ID
BUILDS = {
    "win64": ("godooclip-ffmpeg-9.1-1-win64.tar.xz",
              "6f96175dc67dc6f252b399f58a09456fcfb1e80d1e390b3418d2ddc691fcf4eb", "ffmpeg.exe"),
    "linux64": ("godooclip-ffmpeg-9.1-1-linux64.tar.xz",
                "973f4708509a5c4282f6c7700add673266ecaa7f8ae81f62c086ac0727a7afdd", "ffmpeg"),
}
REPO = "teacher-svb/Godoodads"
DOWNLOAD = "https://github.com/" + REPO + "/releases/download/{tag}/{name}"
API = "https://api.github.com/repos/" + REPO + "/releases/tags/{tag}"
HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_DEST = os.path.normpath(os.path.join(HERE, "..", "ffmpeg"))
BUILD_SCRIPT = os.path.join(HERE, "ffmpeg-build", "run.sh")
# Every archive holds <top>/bin/<binary>, <top>/LICENSE.txt and <top>/NOTICE.txt.
EXTRA_FILES = ("LICENSE.txt", "NOTICE.txt")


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
    """Copies bin/<binary>, LICENSE.txt and NOTICE.txt out of an archive into dest. Returns the missing names."""
    wanted = {"bin/" + binary: binary}
    wanted.update({name: name for name in EXTRA_FILES})
    found = set()

    def take(member_name, read):
        # Archive entries look like godooclip-ffmpeg-<build>-<platform>/bin/ffmpeg.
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
        with tarfile.open(archive, "r:*") as t:
            for member in t:
                if member.isfile():
                    take(member.name, lambda member=member: t.extractfile(member))
    return sorted(set(wanted) - found)


def fetch(platform, dest, keep_archive=None, check=True):
    """Installs one platform. The files are unpacked into a temporary folder next to the final one and
    swapped in only when all of them are written, so a failure or Ctrl-C leaves the previous install
    (or none), never a mix. check=False skips the pinned sha256 (archives built with --build)."""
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
            if check and actual != expected:
                raise SystemExit(f"{platform}: checksum mismatch for {name}: expected {expected}, got {actual}. "
                                 "Nothing was installed.")
            missing = extract(archive, binary, staging)
            if missing:
                raise SystemExit(f"{platform}: {name} lacks {', '.join(missing)}. Nothing was installed.")
        if platform == "linux64" and os.name != "nt":
            os.chmod(os.path.join(staging, binary), 0o755)
        old = os.path.join(dest, f".{platform}.old")
        shutil.rmtree(old, ignore_errors=True)
        if os.path.exists(folder):
            os.rename(folder, old)
        os.rename(staging, folder)
        shutil.rmtree(old, ignore_errors=True)
    finally:
        shutil.rmtree(staging, ignore_errors=True)
    print(f"{platform}: {os.path.join(folder, binary)} ({os.path.getsize(os.path.join(folder, binary)) / 1e6:.1f} MB)")


def build_locally(platforms, dest):
    """Builds the archives with tools/ffmpeg-build/run.sh (Docker) and installs them."""
    if shutil.which("docker") is None or shutil.which("bash") is None:
        raise SystemExit("--build needs docker and bash.")
    with tempfile.TemporaryDirectory() as out:
        subprocess.run(["bash", BUILD_SCRIPT, out, *platforms], check=True)
        for platform in platforms:
            archives = glob.glob(os.path.join(out, f"godooclip-ffmpeg-*-{platform}.tar.xz"))
            if len(archives) != 1:
                raise SystemExit(f"{platform}: the build left {len(archives)} archives in {out}.")
            if sha256_of(archives[0]) != BUILDS[platform][1]:
                print(f"{platform}: note: this build differs from the pinned release archive.")
            fetch(platform, dest, archives[0], check=False)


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
    print(f'BUILD_ID = "{tag[len("godooclip-ffmpeg-"):]}"')
    for asset in release["assets"]:
        n = asset["name"]
        for platform in BUILDS:
            if n.endswith(f"-{platform}.tar.xz"):
                print(f'{platform}: {n} {asset.get("digest", "(no digest; download and hash it)")}')


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("platforms", nargs="*", metavar="PLATFORM", help="win64, linux64 (default: both)")
    parser.add_argument("--dest", default=DEFAULT_DEST, help=f"target folder (default: {DEFAULT_DEST})")
    parser.add_argument("--archive", help="use this already downloaded archive (one platform only)")
    parser.add_argument("--build", action="store_true", help="build locally with Docker instead of downloading")
    parser.add_argument("--update", metavar="TAG", help="print the pins for another godooclip-ffmpeg release tag and exit")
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
    if args.archive and args.build:
        parser.error("--archive and --build exclude each other")
    mark_folder(args.dest)
    if args.build:
        build_locally(platforms, args.dest)
        return 0
    for platform in platforms:
        fetch(platform, args.dest, args.archive)
    return 0


if __name__ == "__main__":
    sys.exit(main())
