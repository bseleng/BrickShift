# SPDX-License-Identifier: GPL-3.0-only
"""Exercise the migration tests in isolation without distributing binary inputs."""
import hashlib
import os
import re
import shutil
import subprocess
import tempfile
import zipfile
from pathlib import Path

sandbox = tempfile.TemporaryDirectory(prefix="brickshift-synthetic-")
root = Path(sandbox.name)

source = Path("brickshift").resolve()
test = root / "brickshift"

test.mkdir()

def sha(data):
    return hashlib.sha256(data).hexdigest()

def replace_digest(text, prefix, digest):
    pattern = re.escape(prefix) + r'[0-9a-f]{64}(?=")'

    result, count = re.subn(
        pattern,
        lambda match: prefix + digest,
        text
    )

    if count != 1:
        raise RuntimeError(
            f"Expected exactly one match for {prefix}, got {count}"
        )

    return result

stock = (
    "sys|Dreamcast|Dreamcast|"
    "flycast2021,run:Emulators/Flycast/Flycast.sh|DC|\n"
    "takes|DC|run:Emulators/Flycast/Flycast.sh|chd,cdi,gdi,cue\n"
    "sys|NAOMI|NAOMI|flycast2021|NAOMI|\n"
    "sys|Atomiswave|Atomiswave|flycast2021|ATOMISWAVE|\n"
).encode("utf-8")

modified = (
    "sys|Dreamcast|Dreamcast|flycastrophe|DC|\n"
    "sys|NAOMI|NAOMI|flycast2021|NAOMI|\n"
    "sys|Atomiswave|Atomiswave|flycast2021|ATOMISWAVE|\n"
).encode("utf-8")

legacy = (
    "sys|Dreamcast|Dreamcast|"
    "flycast2021,flycastrophe,run:Emulators/Flycast/Flycast.sh|DC|\n"
    "takes|DC|run:Emulators/Flycast/Flycast.sh|chd,cdi,gdi,cue\n"
    "sys|NAOMI|NAOMI|flycast2021|NAOMI|\n"
    "sys|Atomiswave|Atomiswave|flycast2021|ATOMISWAVE|\n"
).encode("utf-8")

files = {
    "VERSION": b"1.1.2\n",
    "device.sh": b"DEVICE=brick\n",
    "portmaster/device.txt": b"brick\n",
    "cores/flycast2021_libretro.so":
        b"SYNTHETIC-STOCK-CORE\n",
    "systems.cfg": stock,
}

core = b"SYNTHETIC-FLYCASTROPHE-0.4.0\n"
licence = b"SYNTHETIC-LICENCE-FOR-CI-ONLY\n"

image = root / "fixture.bin"
archive = root / "fixture.zip"
manifest = root / "manifest.txt"

rows = []

with image.open("xb") as output:
    for name, data in files.items():
        offset = output.tell()
        output.write(data)

        rows.append(
            f"file 0 0 {offset} {len(data)} r {name}"
        )

manifest.write_bytes(
    ("\n".join(rows) + "\n").encode("utf-8")
)

with zipfile.ZipFile(archive, "x") as z:
    for name, data in (
        ("plorpOS/LICENSE-flycastrophe.txt", licence),
        ("plorpOS/cores/flycastrophe_libretro.so", core),
    ):
        entry = zipfile.ZipInfo(
            name,
            date_time=(2020, 1, 1, 0, 0, 0)
        )

        entry.compress_type = zipfile.ZIP_STORED
        z.writestr(entry, data)

image_hash = sha(image.read_bytes())
archive_hash = sha(archive.read_bytes())
core_hash = sha(core)

card = (source / "Card.cs").read_text(
    encoding="utf-8-sig"
)

tests = (source / "Tests.cs").read_text(
    encoding="utf-8-sig"
)

constants = {
    "Stock": sha(stock),
    "Mod": sha(modified),
    "Legacy": sha(legacy),
    "Core": core_hash,
    "Licence": sha(licence),
    "PlorpHash": archive_hash,
}

# Only temporary test sources receive synthetic digests.

for name, value in constants.items():
    card = replace_digest(
        card,
        f'const string {name} = "',
        value
    )

for name in (
    "VERSION",
    "device.sh",
    "portmaster/device.txt",
    "cores/flycast2021_libretro.so",
):
    card = replace_digest(
        card,
        f'Has("{name}","',
        sha(files[name])
    )

tests = replace_digest(
    tests,
    'Card.VerifyFile(args[0],"',
    image_hash
)

(test / "Card.cs").write_bytes(
    card.encode("utf-8")
)

(test / "Tests.cs").write_bytes(
    tests.encode("utf-8")
)

shutil.copyfile(
    source / "Channel.cs",
    test / "Channel.cs"
)

shutil.copyfile(
    source / "Transfer.cs",
    test / "Transfer.cs"
)

catalog = (
    f"2.0.2|0.4.0|{archive_hash}|{core_hash}\n"
)

(test / "cores.txt").write_bytes(
    catalog.encode("ascii")
)

csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
subprocess.run([
    csc, "/nologo", "/warnaserror+", "/codepage:65001",
    "/r:System.IO.Compression.dll", "/out:FixtureTests.exe",
    test / "Card.cs", test / "Tests.cs",
    test / "Channel.cs", test / "Transfer.cs",
], cwd=root, check=True)
subprocess.run([root / "FixtureTests.exe", image, archive, manifest],
               cwd=root, check=True)
sandbox.cleanup()
