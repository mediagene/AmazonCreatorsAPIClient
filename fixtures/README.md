Swift 版と .NET 版のテストが共通で読むリクエスト / レスポンスの JSON を置く。資格情報や実在のトラッキング ID は含めない。

ProductKit へは `tools/codegen/generate.py --productkit <パス>` で同期する。`responses/captured/` と `errors/validation-browse-node-ids.json` 以外は、仕様の形に沿って手で作ったもので、実 API の応答ではない。

| ファイル | 中身 |
| --- | --- |
| `responses/get-items.json` | GetItems の応答。未知の列挙値（`BACKORDERED`）と未知のフィールド（`futureField`）、一部失敗の `errors` を含む |
| `responses/search-items.json` | SearchItems の応答。絞り込み（`searchRefinements`）と未知のフィールドを含む |
| `responses/get-variations.json` | GetVariations の応答。`variationSummary`（価格帯、次元）を含む |
| `responses/get-browse-nodes.json` | GetBrowseNodes の応答。祖先の連鎖、子、一部失敗の `errors` を含む |
| `responses/captured/*.json` | 実 API（www.amazon.co.jp、2026-12-04）の GetItems / SearchItems / GetVariations / GetBrowseNodes の応答を `tools/capture/sanitize.py` で縮めたもの。キーと型と列挙値と数値はそのまま、ASIN や商品の文章は架空の値 |
| `errors/validation-browse-node-ids.json` | 実 API の 400。`browseNodeIds` に `0` を渡したときのもので、`fieldList` がない |
| `requests/*.json` | テストが組み立てる各操作の要求を直列化したときの期待値 |
| `errors/throttle.json` | 429 ThrottleException（`retryAfterSeconds` 付き） |
| `errors/validation.json` | 400 ValidationException（`fieldList` 付き） |
| `errors/unauthorized.json` | 401 UnauthorizedException（TokenExpired） |
| `errors/access-denied.json` | 403 AccessDeniedException（AssociateNotEligible） |
| `errors/not-found.json` | 404 ResourceNotFoundException |
| `errors/internal-server.json` | 500 InternalServerException |
