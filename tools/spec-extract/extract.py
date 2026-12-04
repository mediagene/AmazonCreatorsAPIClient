"""Node.js 版 Creators API SDK のソースから OpenAPI 3.1 の仕様を逆抽出する。

公式の仕様ファイルは配布されていないため、OpenAPI Generator が出力した
JS モデル（JSDoc の @member、RequiredProperties、列挙定数）と DefaultApi.js
の操作定義を読み、overrides.json の補正を当てて spec/creatorsapi.yaml を書く。

    python3 -I tools/spec-extract/extract.py --sdk <creatorsapi-nodejs-sdk のパス>
    python3 -I tools/spec-extract/extract.py --sdk <パス> --check   # 差分があれば失敗

標準ライブラリだけで動く。SDK のコードは読むだけで実行しない。
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_OUT = ROOT / "spec" / "creatorsapi.yaml"
DEFAULT_OVERRIDES = Path(__file__).resolve().parent / "overrides.json"

ENUM_VALUE = re.compile(r'^\s*"([^"]+)"\s*=\s*"([^"]+)";', re.M)
MEMBER_BLOCK = re.compile(
    r"/\*\*(?P<doc>(?:(?!\*/).)*?)\*/\s*\n\s*(?P<cls>\w+)\.prototype\['(?P<name>\w+)'\]\s*=\s*undefined;",
    re.S,
)
MEMBER_TAG = re.compile(r"@member\s+\{(?P<type>[^}]+)\}\s+(?P<name>\w+)")
REQUIRED = re.compile(r"\.RequiredProperties\s*=\s*\[(?P<items>[^\]]*)\]")
OPERATION = re.compile(
    r"/\*\*(?P<doc>(?:(?!\*/).)*?)\*/\s*\n\s*(?P<op>\w+)WithHttpInfo\(xMarketplace,\s*(?P<arg>\w+)\)\s*\{"
    r"(?P<body>.*?)return this\.apiClient\.callApi\(\s*'(?P<path>[^']+)',\s*'(?P<method>[A-Z]+)'",
    re.S,
)
RETURN_TYPE = re.compile(r"let returnType = (\w+);")

ERROR_RESPONSES = {
    "400": "ValidationExceptionResponseContent",
    "401": "UnauthorizedExceptionResponseContent",
    "403": "AccessDeniedExceptionResponseContent",
    "404": "ResourceNotFoundExceptionResponseContent",
    "429": "ThrottleExceptionResponseContent",
    "500": "InternalServerExceptionResponseContent",
}


def doc_text(raw: str) -> str:
    lines = []
    for line in raw.splitlines():
        line = line.strip().lstrip("*").strip()
        if not line or line.startswith("@"):
            continue
        lines.append(line)
    return " ".join(lines).strip()


def js_type_to_schema(js_type: str) -> dict:
    t = js_type.strip()
    if t.startswith("Array.<") and t.endswith(">"):
        return {"type": "array", "items": js_type_to_schema(t[len("Array.<"):-1])}
    if t.startswith("Object.<") and t.endswith(">"):
        _, value = t[len("Object.<"):-1].split(",", 1)
        return {"type": "object", "additionalProperties": js_type_to_schema(value)}
    if t.startswith("module:model/"):
        return {"$ref": "#/components/schemas/" + t[len("module:model/"):]}
    return {
        "String": {"type": "string"},
        "Boolean": {"type": "boolean"},
        "Number": {"type": "number"},
        "Object": {"type": "object"},
    }[t]


def parse_model(path: Path) -> dict:
    src = path.read_text(encoding="utf-8")
    name = path.stem
    if "@enum" in src:
        values = [v for k, v in ENUM_VALUE.findall(src)]
        return {"type": "string", "enum": values, "x-open-enum": True}

    schema: dict = {"type": "object", "properties": {}}
    for m in MEMBER_BLOCK.finditer(src):
        if m["cls"] != name:
            continue
        tag = MEMBER_TAG.search(m["doc"])
        if not tag or tag["name"] != m["name"]:
            raise ValueError(f"{name}.{m['name']}: @member タグが読めない")
        prop = js_type_to_schema(tag["type"])
        desc = doc_text(m["doc"])
        if desc:
            prop = {"description": desc, **prop} if "$ref" not in prop else {"description": desc, "allOf": [prop]}
        schema["properties"][m["name"]] = prop
    req = REQUIRED.search(src)
    if req and req["items"].strip():
        schema["required"] = [s.strip().strip('"') for s in req["items"].split(",")]
    return schema


def parse_operations(api_js: Path) -> list[dict]:
    src = api_js.read_text(encoding="utf-8")
    ops = []
    for m in OPERATION.finditer(src):
        rt = RETURN_TYPE.search(m["body"])
        request_model = m["arg"][0].upper() + m["arg"][1:]
        ops.append({
            "operationId": m["op"],
            "path": m["path"],
            "method": m["method"].lower(),
            "description": doc_text(m["doc"]),
            "request": request_model,
            "response": rt[1] if rt else None,
        })
    if not ops:
        raise ValueError("DefaultApi.js から操作を読めなかった")
    return ops


def apply_overrides(schemas: dict, ops: list[dict], ov: dict) -> tuple[dict, list[dict]]:
    excluded = set(ov.get("excludeSchemas", []))
    schemas = {k: v for k, v in schemas.items() if k not in excluded}
    ops = [o for o in ops if o["operationId"] not in set(ov.get("excludeOperations", []))]

    def prop(ref: str) -> dict:
        model, field = ref.split(".")
        return schemas[model]["properties"][field]

    for ref, fmt in ov.get("integerFields", {}).items():
        p = prop(ref)
        target = p["items"] if p.get("type") == "array" else p
        if target.get("type") != "number":
            raise ValueError(f"{ref}: Number ではないので integer にできない")
        target["type"] = "integer"
        target["format"] = fmt

    for ref, extra in ov.get("constraints", {}).items():
        prop(ref).update(extra)

    for name, spec in ov.get("addEnums", {}).items():
        if name in schemas:
            raise ValueError(f"{name}: 既にあるスキーマ")
        schemas[name] = {"type": "string", "enum": spec["values"], "x-open-enum": True,
                         "description": spec["description"]}
        for ref in spec["usedBy"]:
            p = prop(ref)
            if p.get("type") != "string":
                raise ValueError(f"{ref}: string ではないので列挙にできない")
            desc = p.get("description")
            ref_obj = {"$ref": f"#/components/schemas/{name}"}
            new = {"description": desc, "allOf": [ref_obj]} if desc else ref_obj
            p.clear()
            p.update(new)

    for model, fields in ov.get("addFields", {}).items():
        for field, spec in fields.items():
            if field in schemas[model]["properties"]:
                raise ValueError(f"{model}.{field}: 既にあるフィールド")
            schemas[model]["properties"][field] = spec

    for ref, note in ov.get("notes", {}).items():
        if "." in ref:
            prop(ref)["x-note"] = note
        else:
            schemas[ref]["x-note"] = note

    for name, schema in schemas.items():
        for p in schema.get("properties", {}).values():
            for r in re.findall(r"#/components/schemas/(\w+)", json.dumps(p)):
                if r not in schemas:
                    raise ValueError(f"{name}: 除外したスキーマ {r} を参照している")
    return schemas, ops


def build_document(schemas: dict, ops: list[dict], ov: dict, sdk_version: str) -> dict:
    paths: dict = {}
    for o in sorted(ops, key=lambda o: o["path"]):
        responses = {"200": {
            "description": "成功。部分的な失敗は本文の errors に入る。",
            "content": {"application/json": {"schema": {"$ref": f"#/components/schemas/{o['response']}"}}},
        }}
        for status, model in ERROR_RESPONSES.items():
            responses[status] = {"$ref": f"#/components/responses/{model.removesuffix('ResponseContent')}"}
        paths[o["path"]] = {o["method"]: {
            "operationId": o["operationId"],
            "description": o["description"],
            "parameters": [{"$ref": "#/components/parameters/XMarketplace"}],
            "requestBody": {"required": True, "content": {"application/json": {
                "schema": {"$ref": f"#/components/schemas/{o['request']}"}}}},
            "responses": responses,
        }}

    responses = {
        model.removesuffix("ResponseContent"): {
            "description": f"HTTP {status}",
            "content": {"application/json": {"schema": {"$ref": f"#/components/schemas/{model}"}}},
        }
        for status, model in ERROR_RESPONSES.items()
    }

    return {
        "openapi": "3.1.0",
        "info": {
            "title": "Amazon Creators API",
            "version": ov["apiVersion"],
            "description": (
                f"Node.js 版 SDK {sdk_version} から tools/spec-extract で逆抽出した仕様。"
                "手で編集せず、補正は tools/spec-extract/overrides.json に書く。"
            ),
        },
        "servers": [{"url": "https://creatorsapi.amazon"}],
        "security": [{"oauth2": []}],
        "paths": paths,
        "components": {
            "parameters": {"XMarketplace": {
                "name": "x-marketplace", "in": "header", "required": True,
                "description": "対象のマーケットプレイス。例: www.amazon.co.jp",
                "schema": {"type": "string"},
            }},
            "securitySchemes": {"oauth2": {
                "type": "oauth2",
                "description": ov["authDescription"],
                "flows": {"clientCredentials": {
                    "tokenUrl": "https://api.amazon.co.jp/auth/o2/token",
                    "scopes": {"creatorsapi::default": "Creators API"},
                }},
            }},
            "responses": responses,
            "schemas": dict(sorted(schemas.items())),
        },
    }


PLAIN_KEY = re.compile(r"^[A-Za-z_$/][A-Za-z0-9_\-./$:]*$")


def to_yaml(value, indent: int = 0) -> str:
    pad = "  " * indent

    def scalar(v) -> str:
        if isinstance(v, bool):
            return "true" if v else "false"
        if isinstance(v, (int, float)):
            return json.dumps(v)
        return json.dumps(v, ensure_ascii=False)

    def key(k: str) -> str:
        return k if PLAIN_KEY.match(k) and k not in ("true", "false", "null", "yes", "no") else json.dumps(k)

    out = []
    if isinstance(value, dict):
        for k, v in value.items():
            if isinstance(v, (dict, list)) and v:
                out.append(f"{pad}{key(k)}:\n{to_yaml(v, indent + 1)}")
            else:
                out.append(f"{pad}{key(k)}: {scalar(v) if not isinstance(v, (dict, list)) else ('{}' if isinstance(v, dict) else '[]')}")
    else:
        for v in value:
            if isinstance(v, dict) and v:
                body = to_yaml(v, indent + 1)
                out.append(f"{pad}- {body.lstrip()}")
            elif isinstance(v, list) and v:
                out.append(f"{pad}-\n{to_yaml(v, indent + 1)}")
            else:
                out.append(f"{pad}- {scalar(v)}")
    return "\n".join(out)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--sdk", required=True, type=Path, help="creatorsapi-nodejs-sdk のディレクトリ")
    ap.add_argument("--overrides", type=Path, default=DEFAULT_OVERRIDES)
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--check", action="store_true", help="書かずに既存ファイルと比較する")
    args = ap.parse_args()

    sdk = args.sdk.resolve()
    package = json.loads((sdk / "package.json").read_text(encoding="utf-8"))
    ov = json.loads(args.overrides.read_text(encoding="utf-8"))

    schemas = {p.stem: parse_model(p) for p in sorted((sdk / "src" / "model").glob("*.js"))}
    ops = parse_operations(sdk / "src" / "api" / "DefaultApi.js")
    schemas, ops = apply_overrides(schemas, ops, ov)
    doc = build_document(schemas, ops, ov, package["version"])

    text = "# 生成ファイル。tools/spec-extract/extract.py で再生成すること。\n" + to_yaml(doc) + "\n"
    if args.check:
        current = args.out.read_text(encoding="utf-8") if args.out.exists() else ""
        if current != text:
            print(f"{args.out} が SDK と overrides.json から再生成した内容と一致しない", file=sys.stderr)
            return 1
        print("一致")
        return 0
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(text, encoding="utf-8")
    print(f"{args.out}: 操作 {len(ops)}、スキーマ {len(schemas)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
