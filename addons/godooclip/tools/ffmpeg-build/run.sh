#!/usr/bin/env bash
# Builds godooclip's minimal ffmpeg on this machine with Docker (brief godooclip §4.5).
#
#   run.sh <out_dir> [linux64] [win64]
#
# Builds the image from ./Dockerfile.<platform> (one per platform), then runs build.sh in it as the current user, so the archives in
# <out_dir> are yours. Sources are downloaded inside the container and checked by sha256.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[[ $# -ge 1 ]] || { printf 'usage: run.sh <out_dir> [linux64] [win64]\n' >&2; exit 2; }
command -v docker >/dev/null || { printf 'run.sh: docker is needed\n' >&2; exit 1; }
out="$1"
shift
mkdir -p "$out"
out="$(cd "$out" && pwd)"

platforms=("$@")
[[ ${#platforms[@]} -gt 0 ]] || platforms=(linux64 win64)
for platform in "${platforms[@]}"; do
  [[ -f "$here/Dockerfile.$platform" ]] || { printf 'run.sh: unknown platform %s\n' "$platform" >&2; exit 2; }
  image="godooclip-ffmpeg-build-$platform"
  docker build -q -t "$image" -f "$here/Dockerfile.$platform" "$here" >/dev/null
  docker run --rm --user "$(id -u):$(id -g)" \
    -e SOURCE_DATE_EPOCH="${SOURCE_DATE_EPOCH:-0}" \
    --tmpfs /build:exec,uid="$(id -u)",gid="$(id -g)" \
    -v "$here/build.sh:/opt/build.sh:ro" -v "$out:/out" \
    "$image" bash /opt/build.sh /out "$platform"
done
