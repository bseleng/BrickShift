#!/usr/bin/env python3
"""Compare launcher phases. Pass one log per boot. Excludes firmware/kernel time."""
import argparse
import re
import statistics
from pathlib import Path

MARK = re.compile(r"boot:\s+([a-z0-9+ ]+?)\s+(\d+) ms\s*$")

def read_boot(path):
    marks = {}
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        match = MARK.search(line)
        if not match:
            continue
        key, value = match.groups()
        if key in marks:
            raise ValueError(f"{path}: несколько запусков или повтор этапа {key}")
        marks[key] = int(value)
    if "first frame" not in marks:
        raise ValueError(f"{path}: нет отметки first frame")
    return marks

def main():
    parser = argparse.ArgumentParser(description="Время от запуска оболочки до первого кадра, без ядра Linux и загрузчика")
    parser.add_argument("logs", nargs="+", type=Path)
    args = parser.parse_args()
    try:
        boots = [read_boot(p) for p in args.logs]
    except (OSError, ValueError) as err:
        parser.error(str(err))
    print("Этап                    n   минимум   медиана   максимум (мс от старта оболочки)")
    for key in dict.fromkeys(k for row in boots for k in row):
        values = [b[key] for b in boots if key in b]
        print(f"{key:21} {len(values):3} {min(values):9} {statistics.median(values):9g} {max(values):10}")

if __name__ == "__main__":
    main()
