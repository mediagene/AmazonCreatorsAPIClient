#!/usr/bin/env python3
"""capture.sh で保存した実応答を、公開リポジトリに置けるフィクスチャへ縮める。

形（キー、型、入れ子、列挙値、数値）は残し、商品固有の文章や識別子は置き換える。
- 配列は先頭から数件に切り詰める（items, browseNodes, variants, displayValues, bins）
- ASIN、親 ASIN、EAN/UPC、型番、出品者 ID、画像のファイル名を連番の架空の値に置き換える
- タイトル、特徴、保証の文章を「Title 1」のような仮の文に置き換える
- パートナータグは capture.sh の時点で example-22 になっている前提で、残っていたら失敗にする

使い方: python3 -I tools/capture/sanitize.py <入力 JSON> <出力 JSON>
"""
import json
import re
import sys

LIMITS = {"items": 2, "browseNodes": 2, "variants": 1, "displayValues": 2, "bins": 3}
TEXT_PARENTS = {"title", "features", "warranty"}


class Sanitizer:
    def __init__(self):
        self.ids = {}

    def fake(self, kind, value, fmt):
        key = (kind, value)
        if key not in self.ids:
            self.ids[key] = fmt.format(sum(1 for k in self.ids if k[0] == kind) + 1)
        return self.ids[key]

    def asin(self, value):
        return self.fake("asin", value, "B0000000{:02d}")

    def string(self, key, parent, value):
        if key in ("asin", "parentASIN"):
            return self.asin(value)
        if key == "id" and parent == "merchantInfo":
            return self.fake("merchant", value, "AEXAMPLEMERCHANT{:02d}")
        if key == "url" and "media-amazon.com/images/I/" in value:
            return re.sub(r"/I/[^._]+", lambda m: "/I/" + self.fake("image", m.group(0), "example{:02d}"), value)
        if key == "detailPageURL":
            return re.sub(r"/dp/([A-Z0-9]{10})", lambda m: "/dp/" + self.asin(m.group(1)), value)
        if key == "displayValue" and parent in TEXT_PARENTS:
            return self.fake(parent, value, parent.capitalize() + " {}")
        if key == "displayValue" and parent in ("itemPartNumber", "model"):
            return self.fake("model", value, "MODEL{:02d}")
        return value

    def walk(self, value, key=None, parent=None):
        if isinstance(value, dict):
            return {k: self.walk(v, k, key) for k, v in value.items()}
        if isinstance(value, list):
            limit = LIMITS.get(key)
            kept = value[:limit] if limit else value
            if key == "displayValues" and parent in ("eans", "upcs"):
                return [self.fake(parent, v, "0000000000{:03d}") for v in kept]
            if key == "displayValues" and parent in TEXT_PARENTS:
                return [self.fake(parent, v, parent.capitalize() + " {}") for v in kept]
            return [self.walk(v, key, parent) for v in kept]
        if isinstance(value, str):
            return self.string(key, parent, value)
        return value


def main(src, dst):
    with open(src, encoding="utf-8") as f:
        data = json.load(f)
    text = json.dumps(Sanitizer().walk(data), ensure_ascii=False, indent=2) + "\n"
    if re.search(r"tag=(?!example-22)", text):
        sys.exit("example-22 以外のパートナータグが残っています")
    with open(dst, "w", encoding="utf-8") as f:
        f.write(text)


if __name__ == "__main__":
    main(*sys.argv[1:3])
