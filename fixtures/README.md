Swift 版と .NET 版のテストが共通で読むリクエスト / レスポンスの JSON を置く。資格情報や実在のトラッキング ID は含めない。

ProductKit へは `tools/codegen/generate.py --productkit <パス>` で同期する。どれも仕様の形に沿って手で作ったもので、実 API の応答ではない。T6 で実 API の応答を匿名化して足す。

| ファイル | 中身 |
| --- | --- |
| `responses/get-items.json` | GetItems の応答。未知の列挙値（`BACKORDERED`）と未知のフィールド（`futureField`）、一部失敗の `errors` を含む |
| `responses/search-items.json` | SearchItems の応答。絞り込み（`searchRefinements`）と未知のフィールドを含む |
| `responses/get-variations.json` | GetVariations の応答。`variationSummary`（価格帯、次元）を含む |
| `responses/get-browse-nodes.json` | GetBrowseNodes の応答。祖先の連鎖、子、一部失敗の `errors` を含む |
| `requests/*.json` | テストが組み立てる各操作の要求を直列化したときの期待値 |
| `errors/throttle.json` | 429 ThrottleException（`retryAfterSeconds` 付き） |
| `errors/validation.json` | 400 ValidationException（`fieldList` 付き） |
| `errors/unauthorized.json` | 401 UnauthorizedException（TokenExpired） |
| `errors/access-denied.json` | 403 AccessDeniedException（AssociateNotEligible） |
| `errors/not-found.json` | 404 ResourceNotFoundException |
| `errors/internal-server.json` | 500 InternalServerException |
