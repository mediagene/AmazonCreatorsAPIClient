namespace Mediagene.AmazonCreatorsApi;

/// <summary><c>x-marketplace</c> ヘッダーに入れる値。</summary>
public static class Marketplaces
{
    /// <summary>日本。</summary>
    public const string Japan = "www.amazon.co.jp";

    /// <summary>米国。</summary>
    public const string UnitedStates = "www.amazon.com";

    /// <summary>英国。</summary>
    public const string UnitedKingdom = "www.amazon.co.uk";
}

/// <summary>クライアントの設定。</summary>
public sealed class CreatorsApiOptions
{
    /// <summary>対象のマーケットプレイス。既定は日本。</summary>
    public string Marketplace { get; set; } = Marketplaces.Japan;

    /// <summary>クライアント側のレート制限。null で無制限。初期割り当ては 1 TPS。</summary>
    public double? RequestsPerSecond { get; set; } = 1;

    /// <summary>429 / 500 の再試行回数。</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>これより長く待てと言われたら再試行せずに例外にする。</summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>指数バックオフの初回の待ち時間。</summary>
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>API のベース URL。</summary>
    public Uri BaseAddress { get; set; } = CreatorsApiInfo.DefaultBaseAddress;
}
