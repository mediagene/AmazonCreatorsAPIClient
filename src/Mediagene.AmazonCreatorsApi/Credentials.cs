namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// 資格情報のバージョン。どのトークン発行元に、どの形式で問い合わせるかを決める。
/// </summary>
/// <remarks>
/// 3.x は Login with Amazon（JSON 本文、scope は <c>creatorsapi::default</c>）、
/// 2.x は Cognito（form-urlencoded、scope は <c>creatorsapi/default</c>）。日本は 3.3。
/// </remarks>
/// <param name="Value">"3.3" のようなバージョン文字列。</param>
public readonly record struct CredentialVersion(string Value)
{
    /// <summary>2.1（Cognito、us-east-1）。</summary>
    public static CredentialVersion CognitoNorthAmerica => new("2.1");

    /// <summary>2.2（Cognito、eu-south-2）。</summary>
    public static CredentialVersion CognitoEurope => new("2.2");

    /// <summary>2.3（Cognito、us-west-2）。</summary>
    public static CredentialVersion CognitoFarEast => new("2.3");

    /// <summary>3.1（Login with Amazon、api.amazon.com）。</summary>
    public static CredentialVersion LwaNorthAmerica => new("3.1");

    /// <summary>3.2（Login with Amazon、api.amazon.co.uk）。</summary>
    public static CredentialVersion LwaEurope => new("3.2");

    /// <summary>3.3（Login with Amazon、api.amazon.co.jp）。日本はこれ。</summary>
    public static CredentialVersion LwaFarEast => new("3.3");

    internal bool UsesLoginWithAmazon => (Value ?? "").StartsWith("3.", StringComparison.Ordinal);

    internal string Scope => UsesLoginWithAmazon ? "creatorsapi::default" : "creatorsapi/default";

    internal Uri GetTokenEndpoint() => new(Value switch
    {
        "2.1" => "https://creatorsapi.auth.us-east-1.amazoncognito.com/oauth2/token",
        "2.2" => "https://creatorsapi.auth.eu-south-2.amazoncognito.com/oauth2/token",
        "2.3" => "https://creatorsapi.auth.us-west-2.amazoncognito.com/oauth2/token",
        "3.1" => "https://api.amazon.com/auth/o2/token",
        "3.2" => "https://api.amazon.co.uk/auth/o2/token",
        "3.3" => "https://api.amazon.co.jp/auth/o2/token",
        _ => throw new UnsupportedCredentialVersionException($"対応していない資格情報のバージョンです: {Value}") { Version = Value },
    });

    /// <summary>Authorization: Bearer に続ける値。2.x だけバージョンを添える。</summary>
    internal string BearerParameter(string token) => UsesLoginWithAmazon ? token : $"{token}, Version {Value}";

    /// <inheritdoc/>
    public override string ToString() => Value ?? "";
}

/// <summary>Creators API の資格情報。</summary>
/// <param name="ClientId">クライアント ID。</param>
/// <param name="ClientSecret">クライアントシークレット。</param>
/// <param name="Version">資格情報のバージョン。</param>
public sealed record CreatorsApiCredentials(string ClientId, string ClientSecret, CredentialVersion Version)
{
    /// <summary>ログに秘密が漏れないよう、シークレットは伏せる。</summary>
    public override string ToString() =>
        $"CreatorsApiCredentials {{ ClientId = {ClientId}, ClientSecret = <redacted>, Version = {Version} }}";
}

/// <summary>
/// 資格情報を渡す口。保管場所（資格情報マネージャーや設定ファイル）はアプリ側が決める。
/// </summary>
/// <remarks>呼ばれるたびに最新の値を返してよい。資格情報が差し替わると、トークンも自動で取り直す。</remarks>
public interface ICredentialProvider
{
    /// <summary>現在の資格情報を返す。</summary>
    ValueTask<CreatorsApiCredentials> GetCredentialsAsync(CancellationToken cancellationToken);
}

/// <summary>固定の資格情報を返すだけの実装。</summary>
public sealed class StaticCredentialProvider : ICredentialProvider
{
    private readonly CreatorsApiCredentials credentials;

    /// <summary>資格情報を受け取る。</summary>
    public StaticCredentialProvider(CreatorsApiCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        this.credentials = credentials;
    }

    /// <inheritdoc/>
    public ValueTask<CreatorsApiCredentials> GetCredentialsAsync(CancellationToken cancellationToken) => ValueTask.FromResult(credentials);
}
