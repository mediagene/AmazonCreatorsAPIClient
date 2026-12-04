# spec-extract

Amazon が配布する Node.js 版 Creators API SDK のソースから `spec/creatorsapi.yaml`（OpenAPI 3.1）を逆抽出するスクリプトです。公式の仕様ファイルが配布されていないため、OpenAPI Generator が出力した JS モデルの JSDoc（`@member`）、`RequiredProperties`、列挙の定数、`DefaultApi.js` の操作定義を読み取ります。

SDK のコードは読むだけで実行しません。SDK 自体はこのリポジトリに含めていないので、手元に展開したディレクトリを渡してください。

```sh
python3 -I tools/spec-extract/extract.py --sdk path/to/creatorsapi-nodejs-sdk
python3 -I tools/spec-extract/extract.py --sdk path/to/creatorsapi-nodejs-sdk --check
```

`--check` は書き込まずに既存の `spec/creatorsapi.yaml` と比較し、差分があれば終了コード 1 を返します。

## 補正（overrides.json）

JS の型情報だけでは決まらないものや、公開リファレンスと食い違うものは `overrides.json` に書きます。生成された YAML を直接編集しないでください。

| キー | 用途 |
| --- | --- |
| `excludeOperations` / `excludeSchemas` | 移植しない操作とモデル（Feeds / Reports） |
| `integerFields` | JS では `Number` だが整数であるフィールド |
| `constraints` | 件数の上限など、公開リファレンスにある制約 |
| `addEnums` | SDK では素の文字列だが、公開リファレンスに値の一覧がある列挙 |
| `addFields` | 公開リファレンスにあって SDK に無いフィールド |
| `notes` | 食い違いのメモ（`x-note` として出力） |

列挙はすべて `x-open-enum: true` を付けます。未知の値を受け取ってもデコードを失敗させないよう、生成器はこれを開いた列挙として出力します。
