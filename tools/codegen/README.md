# codegen

`spec/creatorsapi.yaml` から C# のモデル、開いた列挙、操作定義を生成します。Swift 側は ProductKit のビルドプラグイン（apple/swift-openapi-generator）がモデルとクライアントを作るので、ここではその入力となる派生 spec（`openapi.yaml`、応答側の `required` を外したもの）と生成器の設定、開いた列挙（`Generated/Enums.swift`）だけを書きます。依存は PyYAML だけです。

```sh
python3 -m venv .venv && .venv/bin/pip install pyyaml
.venv/bin/python -I tools/codegen/generate.py                          # C# を src/Mediagene.AmazonCreatorsApi/Generated に書く
.venv/bin/python -I tools/codegen/generate.py --productkit ../ProductKit   # Swift の生成器入力とフィクスチャも ProductKit に書く
.venv/bin/python -I tools/codegen/generate.py --productkit ../ProductKit --check
```

`--check` は書き込まずに比較し、差分があれば終了コード 1 を返します。CI は C# 側だけを検査し、ProductKit 側は生成物に埋め込んだ `spec-sha256` を ProductKit の CI が検査します。

## 生成の方針

列挙は `x-open-enum` を前提に「開いた列挙」として出力します。Swift では `OpenEnum` に準拠した `RawRepresentable` の struct、C# では `IOpenEnum<T>` を実装した `readonly record struct` です。Swift では swift-openapi-generator の `typeOverrides` で生成型をこの struct に差し替えます（生成器の素の列挙は閉じていて、未知の値でデコードが失敗するため）。Amazon が値を足しても、既存のアプリがデコードに失敗して商品取得ごと止まることはありません。未知の値は `rawValue` / `Value` で読めます。

`required` は要求側（リクエスト本文から到達できるスキーマ）だけで守ります。応答側は Resources の指定によって何が欠けるか分からないため、すべて省略可能にしています。

名前は、Swift では生成器の idiomatic 命名に従います（`type` のような予約語は `_type`）。C# では .NET の命名規約に合わせて PascalCase にし、略語は先頭だけ大文字にします（`detailPageURL` は `DetailPageUrl`）。直列化は `JsonPropertyName` で元のキーに戻ります。


C# の直列化は `CreatorsApiJsonContext`（System.Text.Json のソース生成）を通します。リフレクションを使わないので、トリミングと Native AOT に耐えます。
