#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-only
# Import only third-party emulator dependencies from the pinned upstream release.
# Linux, bootloader, frontend, launcher, init and Flycastrophe come from source.
set -euo pipefail
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
curl -fL https://github.com/tarikbc/ZyperOS/releases/download/v1.1.2/ZyperOS-v1.1.2-brick.img.xz -o "$tmp/base.xz"
echo "1cf860079b4ec29b8876334c6747365839bdd8781c10a4f795683d8e6ae3b74c  $tmp/base.xz" | sha256sum -c
xz -d "$tmp/base.xz"
root=usr/share/zyperos/card/ZyperOS
unsquashfs -no-progress -o 71303168 -d "$tmp/tree" "$tmp/base" "$root"
mkdir -p vendor/cores
for p in cores freej2me openbor ppsspp scummvm; do
    cp -R "$tmp/tree/$root/$p" vendor/
done
# The official release strips its cores. Match their exact release checksums
# and all original patch inputs against the source tag before recording stamps.
sha256sum -c brickshift/vendor.sha256
# The 1.1.2 image stores both Mednafen libraries as 0700. The Docker
# builder reads this tree as uid 1000, which can differ from the runner.
# Only grant read access to these verified shared objects in the staging tree.
chmod a+r vendor/cores/mednafen_ngp_libretro.so vendor/cores/mednafen_pce_fast_libretro.so
for name in dsperate fake08 flycast2021 freej2me_plus gambatte mupen64plus_next parallel_n64 pcsx_rearmed ppsspp prboom scummvm tic80 yabasanshiro; do
    sh mk/core-stamp.sh write "$name"
done
sh mk/core-stamp.sh check
