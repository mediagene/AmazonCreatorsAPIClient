namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// SDK 自体の情報。
/// </summary>
public static class CreatorsApiInfo
{
    /// <summary>User-Agent などに埋め込む SDK のバージョン。</summary>
    public const string SdkVersion = "0.1.0";

    /// <summary>API のベース URL。</summary>
    public static readonly Uri DefaultBaseAddress = new("https://creatorsapi.amazon");

    /// <summary>送信する User-Agent。</summary>
    public const string UserAgent = "Mediagene.AmazonCreatorsApi/" + SdkVersion;
}
