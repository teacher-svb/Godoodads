#!/usr/bin/env bash
# Builds godooclip's minimal ffmpeg (brief godooclip §4.5): FFmpeg with only the parts godooclip uses,
# plus openh264, for linux64 and win64. Runs inside the image of ./Dockerfile.<platform>; use ./run.sh
# on a host.
#
#   build.sh <out_dir> [linux64] [win64]      (default: both)
#
# Writes <out_dir>/godooclip-ffmpeg-<BUILD_ID>-<platform>.tar.xz, each holding
# godooclip-ffmpeg-<BUILD_ID>-<platform>/{bin/ffmpeg(.exe),LICENSE.txt,NOTICE.txt}, and SHA256SUMS.
set -euo pipefail

FFMPEG_VERSION=9.1
FFMPEG_SHA256=1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433
FFMPEG_URL="https://ffmpeg.org/releases/ffmpeg-${FFMPEG_VERSION}.tar.xz"
OPENH264_VERSION=2.7.0
OPENH264_SHA256=5178775c8b440073e70920e97d195efff721c0e56d0a78cc82c919e95d54924d
OPENH264_URL="https://github.com/cisco/openh264/archive/refs/tags/v${OPENH264_VERSION}.tar.gz"
# Bump the last number for a new build of the same sources (fetch_ffmpeg.py pins it).
BUILD_ID="${FFMPEG_VERSION}-1"
REPO_URL="https://github.com/teacher-svb/Godoodads"

# Only what godooclip's commands need (Core/FfmpegArgs.cs): raw frames and f32le PCM over pipes,
# openh264 into MPEG-TS, and the .ts plus PCM into .mp4 with AAC.
FFMPEG_FEATURES=(
  --disable-everything --disable-autodetect --disable-network --disable-doc --disable-debug
  --disable-ffplay --disable-ffprobe --enable-static --disable-shared --enable-version3
  --enable-swscale --enable-swresample --enable-libopenh264
  --enable-protocol=pipe,file
  --enable-demuxer=rawvideo,pcm_f32le,mpegts
  --enable-decoder=rawvideo,pcm_f32le
  --enable-encoder=libopenh264,aac
  --enable-muxer=mpegts,mp4
  --enable-parser=h264,aac
  --enable-bsf=h264_mp4toannexb,aac_adtstoasc
  --enable-filter=scale,format,aformat,aresample,null,anull
)

die() { printf 'build.sh: %s\n' "$*" >&2; exit 1; }

fetch() { # url sha256 target
  local url="$1" sha="$2" target="$3"
  if [[ ! -f "$target" ]]; then
    curl -fsSL -o "$target.part" "$url"
    mv "$target.part" "$target"
  fi
  printf '%s  %s\n' "$sha" "$target" | sha256sum -c --quiet - || die "checksum mismatch: $target"
}

build_platform() { # platform out_dir
  local platform="$1" out="$2" work="/build/$1" prefix="/build/$1/prefix" exe=ffmpeg
  local -a h264_make ffmpeg_cross
  case "$platform" in
    linux64)
      h264_make=(OS=linux ARCH=x86_64)
      # openh264 is C++: libstdc++ and libgcc go in statically, so the binary needs only glibc. The
      # flags cover both links: configure's checks (gcc, so -lstdc++ explicitly) and ffmpeg itself (g++).
      ffmpeg_cross=(--extra-ldflags="-static-libgcc -static-libstdc++"
        --extra-libs="-Wl,-Bstatic -lstdc++ -Wl,-Bdynamic -lpthread -lm")
      ;;
    win64)
      exe=ffmpeg.exe
      # The win32 thread model: no winpthreads, so nothing but system DLLs.
      h264_make=(OS=mingw_nt ARCH=x86_64 CC=x86_64-w64-mingw32-gcc-win32 CXX=x86_64-w64-mingw32-g++-win32
        AR=x86_64-w64-mingw32-ar)
      ffmpeg_cross=(--target-os=mingw32 --arch=x86_64 --cross-prefix=x86_64-w64-mingw32-
        --cc=x86_64-w64-mingw32-gcc-win32 --cxx=x86_64-w64-mingw32-g++-win32
        --pkg-config=pkg-config --extra-ldflags="-static" --extra-libs="-lstdc++")
      ;;
    *) die "unknown platform $platform (linux64, win64)" ;;
  esac

  rm -rf "$work"
  mkdir -p "$work" "$prefix"
  tar -xzf /build/src/openh264.tar.gz -C "$work"
  tar -xJf /build/src/ffmpeg.tar.xz -C "$work"

  make -C "$work/openh264-${OPENH264_VERSION}" -j"$(nproc)" "${h264_make[@]}" PREFIX="$prefix" install-static
  # The .pc file names -lstdc++ for a dynamic link; the flags above already link it.
  sed -i 's/ -lstdc++//' "$prefix/lib/pkgconfig/openh264.pc"

  local configure=(./configure --prefix="$prefix" --pkg-config-flags=--static "${ffmpeg_cross[@]}" "${FFMPEG_FEATURES[@]}")
  (cd "$work/ffmpeg-${FFMPEG_VERSION}" &&
    PKG_CONFIG_PATH="$prefix/lib/pkgconfig" PKG_CONFIG_LIBDIR="$prefix/lib/pkgconfig" "${configure[@]}" &&
    make -j"$(nproc)")

  local name="godooclip-ffmpeg-${BUILD_ID}-${platform}" stage="$work/stage"
  mkdir -p "$stage/$name/bin"
  cp "$work/ffmpeg-${FFMPEG_VERSION}/$exe" "$stage/$name/bin/$exe"
  case "$platform" in
    linux64) strip "$stage/$name/bin/$exe" ;;
    win64) x86_64-w64-mingw32-strip "$stage/$name/bin/$exe" ;;
  esac
  write_license "$platform" "$work" > "$stage/$name/LICENSE.txt"
  write_notice "$platform" "$(printf '%q ' "${configure[@]}")" > "$stage/$name/NOTICE.txt"
  # Same bytes for the same files: fixed order, owner and times.
  tar --sort=name --owner=0 --group=0 --numeric-owner --mtime="@${SOURCE_DATE_EPOCH:-0}" \
    -C "$stage" -cf - "$name" | xz -9 -T1 > "$out/$name.tar.xz"
  printf 'built %s (%s bytes)\n' "$out/$name.tar.xz" "$(stat -c %s "$stage/$name/bin/$exe")"
}

write_license() { # platform work
  local platform="$1" work="$2"
  printf '%s\n' "This ffmpeg contains FFmpeg ${FFMPEG_VERSION} (LGPL v3), openh264 ${OPENH264_VERSION} (BSD-2-Clause)" \
    "and, statically linked, the compiler's runtime libraries. Their licences follow." ""
  printf '%s\n' "==== FFmpeg: GNU Lesser General Public License, version 3 ====" ""
  cat "$work/ffmpeg-${FFMPEG_VERSION}/COPYING.LGPLv3"
  printf '\n%s\n\n' "==== FFmpeg: GNU General Public License, version 3 (the LGPL v3 adds permissions to it) ===="
  cat "$work/ffmpeg-${FFMPEG_VERSION}/COPYING.GPLv3"
  write_ffmpeg_file_notices "$work/ffmpeg-${FFMPEG_VERSION}"
  printf '\n%s\n\n' "==== openh264 ${OPENH264_VERSION}: BSD 2-Clause License ===="
  cat "$work/openh264-${OPENH264_VERSION}/LICENSE"
  case "$platform" in
    linux64)
      printf '\n%s\n%s\n' "==== GCC runtime (libstdc++, libgcc) ====" \
        "GPL v3 with the GCC Runtime Library Exception, which allows this use without further conditions."
      ;;
    win64)
      printf '\n%s\n%s\n' "==== GCC runtime (libstdc++, libgcc) ====" \
        "GPL v3 with the GCC Runtime Library Exception, which allows this use without further conditions."
      printf '\n%s\n\n' "==== mingw-w64 runtime (Debian package mingw-w64-common: copyright file) ===="
      cat /usr/share/doc/mingw-w64-common/copyright
      ;;
  esac
}

# FFmpeg's LICENSE.md: "Some other files have MIT/X11/BSD-style licenses", and three libjpeg files ask for
# a credit. This prints the licence header of every such file that went into this binary: the compiled
# sources (from the object files) plus files they include (x86inc/x86util.asm, the jfdctint template).
write_ffmpeg_file_notices() { # ffmpeg_source_dir
  local dir="$1" file
  local -a files=()
  while IFS= read -r file; do files+=("$file"); done < <(
    cd "$dir" && {
      printf '%s\n' libavutil/x86/x86inc.asm libavutil/x86/x86util.asm libavcodec/jfdctint_template.c
      find . -name '*.o' | sed 's/\.o$//' | while IFS= read -r base; do
        for ext in c asm S; do
          if [[ -f "$base.$ext" ]]; then printf '%s\n' "${base#./}.$ext"; fi
        done
      done
    } | sort -u | xargs grep -l -E 'Permission is hereby granted|Redistribution and use|Permission to use, copy|Independent JPEG' --)
  [[ ${#files[@]} -gt 0 ]] || return 0
  printf '\n%s\n' "==== FFmpeg: files under other licences (from their headers) ====" \
    "This software is based in part on the work of the Independent JPEG Group (libavcodec/jfdctfst.c," \
    "jfdctint_template.c, jrevdct.c; FFmpeg's changes to them are in its source history)."
  for file in "${files[@]}"; do
    printf '\n---- %s ----\n' "$file"
    case "$file" in
      *.asm) awk '/^;/ { print; next } NR > 1 { exit }' "$dir/$file" ;;
      *) awk '{ print } /\*\// { exit }' "$dir/$file" ;;
    esac
  done
}

write_notice() { # platform configure_line
  local platform="$1" configure="$2" exe=ffmpeg
  [[ "$platform" == win64 ]] && exe=ffmpeg.exe
  cat <<EOF
${exe} is FFmpeg ${FFMPEG_VERSION} with the H.264 encoder openh264 ${OPENH264_VERSION}, built for godooclip
(build ${BUILD_ID}, ${platform}). godooclip runs it as a separate program to record playtest clips.
It holds only the parts godooclip uses. Licences: ffmpeg-LICENSE.txt (LGPL v3, no GPL parts).

Source code (the LGPL's offer of source):
  FFmpeg ${FFMPEG_VERSION}:  ${FFMPEG_URL}
                 sha256 ${FFMPEG_SHA256}
  openh264 ${OPENH264_VERSION}: ${OPENH264_URL}
                 sha256 ${OPENH264_SHA256}
  Build scripts: ${REPO_URL}/tree/godooclip-ffmpeg-${BUILD_ID}/addons/godooclip/tools/ffmpeg-build
                 (Dockerfile.<platform> with the pinned compiler images, build.sh)

Configure line (shell-quoted; build.sh runs it inside the pinned image):
  ${configure}

H.264 patents: openh264's licence covers copyright only. Cisco pays the H.264 patent royalties only for
the openh264 binaries Cisco distributes itself; this build compiles openh264 from source, so those
royalties do not cover it. It is meant for playtest builds handed to a small group of testers, never
for a public release.
EOF
}

main() {
  [[ $# -ge 1 ]] || die "usage: build.sh <out_dir> [linux64] [win64]"
  local out="$1"
  shift
  local -a platforms=("$@")
  [[ ${#platforms[@]} -gt 0 ]] || platforms=(linux64 win64)
  mkdir -p "$out" /build/src
  out="$(cd "$out" && pwd)"
  fetch "$FFMPEG_URL" "$FFMPEG_SHA256" /build/src/ffmpeg.tar.xz
  fetch "$OPENH264_URL" "$OPENH264_SHA256" /build/src/openh264.tar.gz
  local p
  for p in "${platforms[@]}"; do build_platform "$p" "$out"; done
  (cd "$out" && sha256sum godooclip-ffmpeg-"${BUILD_ID}"-*.tar.xz > SHA256SUMS)
}

main "$@"
