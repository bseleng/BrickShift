"""Generate a disposable test file for the compact writer. Never opens a device."""
from pathlib import Path
import struct
import zlib

M = 1024 * 1024
with Path("prepared.img").open("rb") as source:
    buf = bytearray(source.read(34 * 512))
assert buf[512:520] == b"EFI PART"
assert struct.unpack_from("<QII", buf, 584) == (2, 128, 128)
buf[1024:] = bytes(len(buf) - 1024)
for i, (start, length, name) in enumerate([
    (4, 64, "boot"), (68, 256, "plastron-root"),
    (324, 16, "plastron-state"), (340, 128, "tortos"),
]):
    at = 1024 + i * 128
    buf[at:at+32] = bytes([i + 1]) * 32
    struct.pack_into("<QQ", buf, at + 32, start * 2048, (start + length) * 2048 - 1)
    title = name.encode("utf-16le")
    buf[at+56:at+56+len(title)] = title
struct.pack_into("<I", buf, 600, zlib.crc32(buf[1024:]))
struct.pack_into("<I", buf, 528, 0)
struct.pack_into("<I", buf, 528, zlib.crc32(buf[512:604]))
with Path("legacy-fixture.bin").open("xb") as disk:
    disk.write(buf)
    disk.seek(324 * M)
    disk.write(b"unchanged state")
    disk.seek(340 * M)
    disk.write(b"unchanged games")
