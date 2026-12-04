#!/usr/bin/env bash
# Creators API の実応答を、SDK のデコードを通さずにそのまま保存する（T6 のフィクスチャ用）。
#
# 資格情報は環境変数でだけ受け取り、ファイルにもリポジトリにも書かない。
#   CREATORS_CLIENT_ID / CREATORS_CLIENT_SECRET   3.3（LWA, api.amazon.co.jp）のクライアント
#   CREATORS_PARTNER_TAG                           アソシエイトのトラッキング ID（xxx-22）
#
# 使い方:
#   tools/capture/capture.sh <出力先> <getItems の ASIN...> -- <getVariations の親 ASIN> <BrowseNode ID> [検索語]
#
# トークンを 1 回発行し、API を 4 回呼ぶ（TPD を 4 消費）。呼び出しの間は 1.1 秒あける。
# ONLY=getBrowseNodes のように操作名を空白区切りで渡すと、その操作だけ呼ぶ。
# 保存するときにパートナータグを example-22 に置き換えるが、送る前に中身は目で確かめること。
set -euo pipefail

: "${CREATORS_CLIENT_ID:?未設定}" "${CREATORS_CLIENT_SECRET:?未設定}" "${CREATORS_PARTNER_TAG:?未設定}"

out=${1:?出力先を指定してください}; shift
asins=()
while [ $# -gt 0 ] && [ "$1" != "--" ]; do asins+=("$1"); shift; done
[ "${1:-}" = "--" ] && shift
parent=${1:?getVariations の親 ASIN を指定してください}
node=${2:?BrowseNode ID を指定してください}
keywords=${3:-ワイヤレスイヤホン}
[ ${#asins[@]} -gt 0 ] || { echo "getItems の ASIN を 1 つ以上指定してください" >&2; exit 64; }
mkdir -p "$out"

json_str() { printf '"%s"' "$(printf '%s' "$1" | sed 's/\\/\\\\/g; s/"/\\"/g')"; }
json_list() { local first=1; printf '['; for v in "$@"; do [ $first = 1 ] || printf ','; first=0; json_str "$v"; done; printf ']'; }

GET_ITEMS_RESOURCES='["browseNodeInfo.browseNodes", "browseNodeInfo.browseNodes.ancestor", "browseNodeInfo.browseNodes.salesRank", "browseNodeInfo.websiteSalesRank", "customerReviews.count", "customerReviews.starRating", "images.primary.small", "images.primary.medium", "images.primary.large", "images.primary.highRes", "images.variants.small", "images.variants.medium", "images.variants.large", "images.variants.highRes", "itemInfo.byLineInfo", "itemInfo.contentInfo", "itemInfo.contentRating", "itemInfo.classifications", "itemInfo.externalIds", "itemInfo.features", "itemInfo.manufactureInfo", "itemInfo.productInfo", "itemInfo.technicalInfo", "itemInfo.title", "itemInfo.tradeInInfo", "parentASIN", "offersV2.listings.availability", "offersV2.listings.condition", "offersV2.listings.dealDetails", "offersV2.listings.isBuyBoxWinner", "offersV2.listings.loyaltyPoints", "offersV2.listings.merchantInfo", "offersV2.listings.price", "offersV2.listings.type"]'
SEARCH_ITEMS_RESOURCES='["browseNodeInfo.browseNodes", "browseNodeInfo.browseNodes.ancestor", "browseNodeInfo.browseNodes.salesRank", "browseNodeInfo.websiteSalesRank", "customerReviews.count", "customerReviews.starRating", "images.primary.small", "images.primary.medium", "images.primary.large", "images.primary.highRes", "images.variants.small", "images.variants.medium", "images.variants.large", "images.variants.highRes", "itemInfo.byLineInfo", "itemInfo.contentInfo", "itemInfo.contentRating", "itemInfo.classifications", "itemInfo.externalIds", "itemInfo.features", "itemInfo.manufactureInfo", "itemInfo.productInfo", "itemInfo.technicalInfo", "itemInfo.title", "itemInfo.tradeInInfo", "offersV2.listings.availability", "offersV2.listings.condition", "offersV2.listings.dealDetails", "offersV2.listings.isBuyBoxWinner", "offersV2.listings.loyaltyPoints", "offersV2.listings.merchantInfo", "offersV2.listings.price", "offersV2.listings.type", "parentASIN", "searchRefinements"]'
GET_VARIATIONS_RESOURCES='["browseNodeInfo.browseNodes", "browseNodeInfo.browseNodes.ancestor", "browseNodeInfo.browseNodes.salesRank", "browseNodeInfo.websiteSalesRank", "customerReviews.count", "customerReviews.starRating", "images.primary.small", "images.primary.medium", "images.primary.large", "images.primary.highRes", "images.variants.small", "images.variants.medium", "images.variants.large", "images.variants.highRes", "itemInfo.byLineInfo", "itemInfo.contentInfo", "itemInfo.contentRating", "itemInfo.classifications", "itemInfo.externalIds", "itemInfo.features", "itemInfo.manufactureInfo", "itemInfo.productInfo", "itemInfo.technicalInfo", "itemInfo.title", "itemInfo.tradeInInfo", "parentASIN", "offersV2.listings.availability", "offersV2.listings.condition", "offersV2.listings.dealDetails", "offersV2.listings.isBuyBoxWinner", "offersV2.listings.loyaltyPoints", "offersV2.listings.merchantInfo", "offersV2.listings.price", "offersV2.listings.type", "variationSummary.price.highestPrice", "variationSummary.price.lowestPrice", "variationSummary.variationDimension"]'
GET_BROWSE_NODES_RESOURCES='["browseNodes.ancestor", "browseNodes.children"]'

token_body=$(printf '{"grant_type":"client_credentials","client_id":%s,"client_secret":%s,"scope":"creatorsapi::default"}' \
  "$(json_str "$CREATORS_CLIENT_ID")" "$(json_str "$CREATORS_CLIENT_SECRET")")
token_response=$(curl -sS -X POST https://api.amazon.co.jp/auth/o2/token -H 'Content-Type: application/json' --data-binary @- <<<"$token_body")
token=$(printf '%s' "$token_response" | sed -n 's/.*"access_token"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')
[ -n "$token" ] || { echo "トークンを取れませんでした: $token_response" >&2; exit 1; }

tag=$(json_str "$CREATORS_PARTNER_TAG")
call() {
  local op=$1 body=$2 status
  if [ -n "${ONLY:-}" ] && [[ " $ONLY " != *" $op "* ]]; then return; fi
  status=$(curl -sS -o "$out/$op.json" -w '%{http_code}' -X POST "https://creatorsapi.amazon/catalog/v1/$op" \
    -H "Authorization: Bearer $token" -H 'Content-Type: application/json' -H 'x-marketplace: www.amazon.co.jp' \
    --data-binary @- <<<"$body")
  # パートナータグを伏せる（URL の tag= も本文中の値も）。
  sed -i.bak "s/$(printf '%s' "$CREATORS_PARTNER_TAG" | sed 's/[.[\*^$/]/\\&/g')/example-22/g" "$out/$op.json" && rm -f "$out/$op.json.bak"
  echo "$op: HTTP $status -> $out/$op.json"
  sleep 1.1
}

call getItems "{\"partnerTag\":$tag,\"itemIds\":$(json_list "${asins[@]}"),\"resources\":$GET_ITEMS_RESOURCES}"
call searchItems "{\"partnerTag\":$tag,\"keywords\":$(json_str "$keywords"),\"itemCount\":3,\"resources\":$SEARCH_ITEMS_RESOURCES}"
call getVariations "{\"partnerTag\":$tag,\"asin\":$(json_str "$parent"),\"variationCount\":3,\"resources\":$GET_VARIATIONS_RESOURCES}"
call getBrowseNodes "{\"partnerTag\":$tag,\"browseNodeIds\":[$(json_str "$node"),\"9223372036854775807\"],\"languagesOfPreference\":[\"ja_JP\"],\"resources\":$GET_BROWSE_NODES_RESOURCES}"
