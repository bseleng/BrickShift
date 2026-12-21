#!/bin/sh
# Adapted from thwonp/plorpOS plorpos-v2.0.2 mk/build-flycastrophe-core.sh for BrickShift.
set -e
ROOT=$(cd "$(dirname "$0")/.." && pwd)
SRC=$(mktemp -d)
trap 'rm -rf "$SRC"' EXIT
REPO=https://github.com/Helaas/Flycastrophe.git
PIN=61993940663b48b0367fa481515d39be49ca319d
SHA=544927b3eb9ce65f8a2b1aeb61c817754f1cc5cbd3004374c1ce620079ec7388
IMAGE=brickshift-flycastrophe
GLIBC_MAX=30
docker build -t "$IMAGE" -f "$ROOT/mk/flycastrophe.Dockerfile" "$ROOT/mk"
git init -q "$SRC"
git -C "$SRC" fetch --depth 1 "$REPO" "$PIN"
git -C "$SRC" checkout --detach "$PIN"
git -C "$SRC" submodule update --init --recursive
# One patch, mk/patches/flycastrophe-one-port.patch: the core attached the VMU (slot A1) only once the frontend had
# set all four controller ports, as RetroArch does. Diatom sets port 1 alone, so A1 stayed empty and every game said
# "not enough free blocks" (Sonic Adventure 2, Crazy Taxi 2). With it, port 1 set is enough (plorpos-0spp.11).
git -C "$SRC" apply "$ROOT/mk/patches/flycastrophe-one-port.patch"
# And mk/patches/flycastrophe-cache-userdata.patch: the code cache (<game>.blocks, ~0.3-1 MB a game) goes to the
# device's own $USERDATA_PATH/flycastrophe/ when the resident has one (every plorpOS launch script exports it), not into
# Saves/, which Syncthing shares between devices.
git -C "$SRC" apply "$ROOT/mk/patches/flycastrophe-cache-userdata.patch"
# The image has no git: the version string the core reports comes from here.
GV=$(git -C "$SRC" rev-parse --short=7 HEAD)
sed -i "s/v0.0.0-0-g000000000/v0.4.0-g$GV/; s/\"000000000\"/\"$GV\"/" "$SRC/CMakeLists.txt"
mkdir -p "$SRC/out"

docker run --rm --user "$(id -u):$(id -g)" -e GLIBC_MAX=$GLIBC_MAX -v "$SRC:/w:z" -w /w $IMAGE sh -c '
set -e
P=aarch64-linux-gnu
F="-O2 -mcpu=cortex-a53 -I/opt/gles/include"
cmake -S . -B out/build -G Ninja -DCMAKE_SYSTEM_NAME=Linux -DCMAKE_SYSTEM_PROCESSOR=aarch64 \
  -DCMAKE_C_COMPILER=$P-gcc -DCMAKE_CXX_COMPILER=$P-g++ -DCMAKE_BUILD_TYPE=Release \
  -DLIBRETRO=ON -DFLYCASTROPHE=ON -DUSE_GLES=ON -DUSE_VULKAN=OFF -DUSE_OPENMP=OFF -DUSE_HOST_LIBZIP=ON \
  -DCMAKE_C_FLAGS="$F" -DCMAKE_CXX_FLAGS="$F" -DCMAKE_CXX_STANDARD_LIBRARIES=-lrt >out/cmake.log 2>&1 \
  || { tail -20 out/cmake.log; exit 1; }
cmake --build out/build --target flycast_libretro -j"$(nproc)" >out/build.log 2>&1 \
  || { grep -m5 -B2 -A8 "error" out/build.log; exit 1; }
$P-strip --strip-unneeded -o out/flycastrophe_libretro.so out/build/flycastrophe_libretro.so
so=out/flycastrophe_libretro.so
[ "$($P-nm -D -u $so | grep -v " w " | grep -vc @)" = 0 ] || { echo "!! undefined symbols" >&2; exit 1; }
g=$($P-objdump -T $so | grep -oE "GLIBC_2\.[0-9]+" | sort -uV | tail -1)
echo "glibc: $g; needs: $($P-objdump -p $so | awk "/NEEDED/{printf \"%s \", \$2}")"
[ "$(echo "$g" | cut -d. -f2)" -le "$GLIBC_MAX" ] || { echo "!! needs $g, over 2.$GLIBC_MAX" >&2; exit 1; }
'

SO=$SRC/out/flycastrophe_libretro.so
[ -f "$SO" ] || { echo "!! build failed (see $SRC/out/build.log)" >&2; exit 1; }
GOT=$(sha256sum "$SO" | cut -d' ' -f1)
if [ "$GOT" != "$SHA" ]; then
	echo "!! flycastrophe sha256 $GOT, expected $SHA" >&2
	echo "  The toolchain image or the source changed. Verify the core, then update SHA here." >&2
	exit 1
fi
mkdir -p "$ROOT/vendor/cores"
cp "$SO" "$ROOT/vendor/cores/"
cp "$SRC/LICENSE" "$ROOT/vendor/LICENSE-flycastrophe.txt"
echo "  built  flycastrophe 0.4.0 ($GV) for Brick, A53"
echo "  sha256 $GOT"

sh "$ROOT/mk/core-stamp.sh" write flycastrophe
