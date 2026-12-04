# AmazonCreatorsAPIClient

Amazon Creators API の .NET クライアント（NuGet パッケージ `Mediagene.AmazonCreatorsApi`）です。Amazon が配布する Node.js SDK 1.3.0 を移植したもので、.NET 10 を対象とします。対応する操作は GetItems、SearchItems、GetVariations、GetBrowseNodes の 4 つで、Feeds と Reports は扱いません。

このリポジトリは、Swift 版（[mediagene/ProductKit](https://github.com/mediagene/ProductKit)）と共有する仕様ファイル（`spec/`）、テスト用フィクスチャ（`fixtures/`）、モデルのコード生成器（`tools/codegen/`）の置き場も兼ねます。

## インストール

```
dotnet add package Mediagene.AmazonCreatorsApi
```

## 使い方

資格情報は `ICredentialProvider` で渡します。日本のアソシエイトは credential version 3.3（Login with Amazon、`CredentialVersion.LwaFarEast`）です。クライアントは OAuth のトークンを有効期限の 30 秒前まで使い回し、同時に呼ばれても発行は 1 回にまとめます。

```csharp
using Mediagene.AmazonCreatorsApi;

var credentials = new StaticCredentialProvider(new CreatorsApiCredentials(
    clientId, clientSecret, CredentialVersion.LwaFarEast));

// Windows では DPAPI で暗号化してトークンを保存し、起動のたびの再発行を避けられる。
ITokenStore? store = OperatingSystem.IsWindows() ? new DpapiTokenStore() : null;

using var client = new CreatorsApiClient(new CreatorsApiOptions(), credentials, store);

var response = await client.GetItemsAsync(new GetItemsRequestContent
{
    PartnerTag = "xxxxx-22",
    ItemIds = ["B0XXXXXXXX"],
    Resources = [GetItemsResource.ItemInfoTitle, GetItemsResource.OffersV2ListingsPrice],
});

foreach (var item in response.Value.ItemsResult?.Items ?? [])
{
    Console.WriteLine($"{item.Asin} {item.ItemInfo?.Title?.DisplayValue}");
}
// 一部の ASIN だけ失敗したときは、例外ではなく response.Value.Errors に入る。
// response.FetchedAt は応答を受け取った時刻で、価格の表示に添える取得日時に使える。
```

DI を使う場合は `AddCreatorsApi` で型付き HttpClient として登録します。`ICredentialProvider` は呼び出し側で登録してください。`ITokenStore` を登録しなければメモリに保存します。

```csharp
services.AddSingleton<ICredentialProvider>(new StaticCredentialProvider(credentials));
services.AddCreatorsApi(options => options.Marketplace = Marketplaces.Japan);
// 以後 ICreatorsApiClient を注入して使う。
```

### 設定

`CreatorsApiOptions` の既定値は、マーケットプレイスが日本、クライアント側のレート制限が 1 秒 1 件（初期割り当てに合わせたもので、`null` で無効）、429 と 500 の再試行が 3 回です。再試行の間隔は、応答の `retryAfterSeconds` か `Retry-After` ヘッダーがあればそれに従い、なければ 1 秒、2 秒、4 秒と伸ばします。待てと言われた時間が `MaxRetryDelay`（既定 30 秒）を超えるときは、待たずに例外にします。

### 例外

HTTP の状態に応じて、`ValidationException`（400）、`UnauthorizedException`（401、トークンを 1 回取り直しても駄目だったとき）、`AccessDeniedException`（403、売上条件を満たさないアソシエイトなど）、`ResourceNotFoundException`（404）、`ThrottleException`（429、`RetryAfter` 付き）、`InternalServerException`（500）を投げます。どれも `CreatorsApiException` を継承し、`Error` に API が返した本文を型付きで持ちます。トークンの発行に失敗したときは `TokenAcquisitionException` です。

列挙値（在庫の種類など）は開いた列挙として扱うので、仕様にない値が来ても読み込みは失敗しません。

## 開発

ビルドとテストは `dotnet build AmazonCreatorsAPIClient.slnx` と `dotnet test --solution AmazonCreatorsAPIClient.slnx` です。モデル（`src/Mediagene.AmazonCreatorsApi/Generated/`）は `spec/creatorsapi.yaml` から `tools/codegen/generate.py` で生成するので、手で直さないでください。実 API の応答からフィクスチャを作る手順は `tools/capture/README.md` にあります。

## リリース

`v0.2.0` のようなタグを push すると、`.github/workflows/release.yml` がテストしてから nuget.org に公開します。タグ、csproj の `<Version>`、`CreatorsApiInfo.SdkVersion` の 3 つが一致していないと止まるので、先にこの 2 か所を上げてから main にマージし、そのコミットにタグを打ってください。

公開には API キーを使わず、nuget.org の Trusted Publishing を使います。初回だけ次の準備が要ります。

1. nuget.org の Trusted Publishing で、所有者 `mediagene`、リポジトリ `AmazonCreatorsAPIClient`、ワークフロー `release.yml`、環境 `nuget` のポリシーを作る。
2. GitHub のリポジトリ設定で環境 `nuget` を作る。承認者を設定すれば、公開の直前に人の承認を挟める。
3. リポジトリ変数 `NUGET_USER` に、ポリシーを作った nuget.org のユーザー名（メールアドレスではない）を入れる。
