# spec

`creatorsapi.yaml` は Creators API の仕様（OpenAPI 3.1）で、Swift 版と .NET 版のモデル生成の唯一の入力です。`tools/spec-extract` で Node.js 版 SDK 1.3.0 から生成しているので、直接編集しないでください。

## 公開リファレンスとの食い違い

2026-12-04 時点の [Creators API リファレンス](https://affiliate.amazon.co.jp/creatorsapi/docs/en-us/api-reference) と SDK を突き合わせた結果と、仕様での扱いです。

| 項目 | SDK | 公開リファレンス | 仕様での扱い |
| --- | --- | --- | --- |
| 画像リソース `images.*.highRes` | 要求できる | 一覧に無い。応答のキーは `hiRes` | SDK の値を残し `x-note` を付ける。開いた列挙なので実害は無い |
| `OfferType` の `HAUL` | ある | LIGHTNING_DEAL と SUBSCRIBE_AND_SAVE のみ | SDK の値を残し `x-note` を付ける |
| `OfferAvailabilityV2.type` | 素の文字列 | 8 値の一覧あり | 開いた列挙 `OfferAvailabilityType` |
| `OfferConditionV2.value` | 素の文字列 | New / Used / Refurbished / Unknown | 開いた列挙 `OfferConditionValue` |
| `DealDetails.accessType` | 素の文字列 | ALL / PRIME_EARLY_ACCESS / PRIME_EXCLUSIVE | 開いた列挙 `DealAccessType` |
| `ThrottleException.retryAfterSeconds` | 無い | ある場合がある | 任意の整数フィールドとして追加 |
| `GetItems.itemIds` の件数 | 制約なし | 最大 10 | `maxItems: 10` |
| `SearchItems.itemCount` / `itemPage` | 制約なし | 1〜10 | `minimum` / `maximum` |
| Feeds / Reports の 4 操作 | ある | 操作一覧に無い | 移植対象外として除外 |

`Number` 型のうち件数・ピクセル数・順位・価格フィルタは整数にしました。`OfferSavings.percentage` と `DealDetails.percentClaimed` は整数か小数か確認できないので `number` のままです。実 API の応答で確かめたら `overrides.json` を直します。
