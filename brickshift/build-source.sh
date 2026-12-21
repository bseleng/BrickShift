#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")/.."
[[ $(uname -m) == aarch64 || $(uname -m) == arm64 ]] || {
    echo 'Run on an ARM64 Docker host for the native TF-A toolchain.' >&2; exit 1;
}
python3 tools/i18n.py --check
bash brickshift/dependencies.sh
sh mk/build-flycastrophe.sh
sh mk/core-stamp.sh check
make -C plastron brick-fetch builder
make -C plastron brick-bootloader
make -C plastron brick-kernel
make -C plastron brick
img=plastron/out/brick-sdcard.img
bash brickshift/check-image.sh "$img"
xz -T2 -6 -c "$img" > "$img.xz.partial"
xz -t "$img.xz.partial" --format=xz
mv "$img.xz.partial" "$img.xz"
sha256sum "$img.xz"
