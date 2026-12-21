#!/bin/bash
set -euo pipefail
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
p=usr/share/zyperos/card/ZyperOS
cores=$(realpath vendor/cores)
unsquashfs -no-progress -o 71303168 -d "$tmp/root" "$1" "$p"
cd "$tmp/root/$p"
grep -F 'sys|Dreamcast|Dreamcast|flycastrophe,flycast2021|DC|' systems.cfg
grep -F 'brickshift-source-' BRICKSHIFT
test -s LICENSE-flycastrophe.txt
for s in 'Русский' 'Настройки' 'Сохранить' 'coreopt.DC.reicast_delay_frame_swapping'; do
    LC_ALL=C grep -aFq "$s" zyperos.elf
done
for f in "$cores"/*.so; do
    cmp "$f" "cores/${f##*/}"
done
for f in zyperos.elf cores/flycastrophe_libretro.so cores/flycast2021_libretro.so; do
    readelf -h "$f" | grep AArch64
done
readelf --dyn-syms -W cores/flycastrophe_libretro.so | grep -w retro_load_game
