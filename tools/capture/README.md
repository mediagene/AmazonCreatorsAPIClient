実 API の応答をフィクスチャにする手順。資格情報は環境変数でだけ渡し、生の応答（`captures/`）はコミットしない。

1. `tools/capture/capture.sh captures <ASIN...> -- <親 ASIN> <BrowseNode ID>` で 4 操作の生の応答を保存する。`ONLY=getItems` のように絞ることもできる。
2. `python3 -I tools/capture/sanitize.py captures/getItems.json fixtures/responses/captured/get-items.json` のように、1 つずつ縮める。
3. 縮めた結果を目で確かめてから、`tools/codegen/generate.py --productkit <ProductKit のパス>` で ProductKit へ同期する。
