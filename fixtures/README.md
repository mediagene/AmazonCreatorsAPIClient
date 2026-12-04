Swift 版と .NET 版のテストが共通で読むリクエスト / レスポンスの JSON を置く。資格情報や実在のトラッキング ID は含めない。

ProductKit へは `tools/codegen/generate.py --productkit <パス>` で同期する。

| ファイル | 中身 |
| --- | --- |
| `responses/get-items.json` | 仕様の形に沿って手で作った GetItems の応答。実 API の応答ではない。未知の列挙値（`BACKORDERED`）と未知のフィールド（`futureField`）を含む |
| `requests/get-items.json` | テストが組み立てる GetItems の要求を直列化したときの期待値 |
| `errors/throttle.json` | 429 ThrottleException の本文（`retryAfterSeconds` 付き） |
