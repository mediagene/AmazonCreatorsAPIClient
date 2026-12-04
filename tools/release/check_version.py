#!/usr/bin/env python3
"""タグのバージョンと、csproj の <Version>、CreatorsApiInfo.SdkVersion が一致するか確かめる。

使い方: python3 -I tools/release/check_version.py 0.1.0
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCES = {
    "src/Mediagene.AmazonCreatorsApi/Mediagene.AmazonCreatorsApi.csproj": r"<Version>([^<]+)</Version>",
    "src/Mediagene.AmazonCreatorsApi/CreatorsApiInfo.cs": r'SdkVersion = "([^"]+)"',
}


def main(expected: str) -> int:
    ok = True
    for path, pattern in SOURCES.items():
        match = re.search(pattern, (ROOT / path).read_text(encoding="utf-8"))
        found = match.group(1) if match else None
        if found != expected:
            print(f"{path}: {found} （タグは {expected}）", file=sys.stderr)
            ok = False
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
