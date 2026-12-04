using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>発行済みトークンと、それを使うときの資格情報のバージョン。</summary>
internal sealed record IssuedToken(AccessToken Token, CredentialVersion Version, string Key)
{
    public AuthenticationHeaderValue Authorization => new("Bearer", Version.BearerParameter(Token.Value));
}

/// <summary>
/// トークンのキャッシュと更新を受け持つ。同時に何本要求が来ても発行元への問い合わせは 1 本にまとめる。
/// </summary>
internal sealed class TokenManager(ICredentialProvider credentials, ITokenStore store, HttpClient http, SdkClock clock)
{
    /// <summary>発行元が <c>expires_in</c> を返さなかったときの寿命（秒）。</summary>
    private const double DefaultLifetime = 3600;

    /// <summary>期限ぎりぎりのトークンで送らないための余裕（秒）。</summary>
    private const double ExpiryMargin = 30;

    private readonly Lock gate = new();
    private IssuedToken? cached;
    private Task<IssuedToken>? inFlight;

    public Task<IssuedToken> GetTokenAsync(CancellationToken cancellationToken)
    {
        Task<IssuedToken> task;
        lock (gate)
        {
            if (inFlight is null || inFlight.IsCompleted)
            {
                // 呼び出し元のキャンセルで共有の取得を止めないよう、取得自体はキャンセルしない。
                inFlight = Task.Run(ResolveAsync, CancellationToken.None);
            }
            task = inFlight;
        }
        return task.WaitAsync(cancellationToken);
    }

    /// <summary>401 を受けたトークンを捨てる。別の要求がすでに新しいトークンに替えていれば何もしない。</summary>
    public async ValueTask InvalidateAsync(IssuedToken issued, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (cached?.Token != issued.Token)
            {
                return;
            }
            cached = null;
        }
        await store.RemoveAsync(issued.Key, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IssuedToken> ResolveAsync()
    {
        var current = await credentials.GetCredentialsAsync(CancellationToken.None).ConfigureAwait(false);
        var key = $"{current.Version}/{current.ClientId}";
        var now = clock.UtcNow;

        IssuedToken? known;
        lock (gate)
        {
            known = cached;
        }
        if (known is not null && known.Key == key && known.Token.IsValidAt(now))
        {
            return known;
        }

        var stored = await store.LoadAsync(key, CancellationToken.None).ConfigureAwait(false);
        var issued = stored is not null && stored.IsValidAt(now)
            ? new IssuedToken(stored, current.Version, key)
            : null;
        if (issued is null)
        {
            issued = new IssuedToken(await FetchAsync(current).ConfigureAwait(false), current.Version, key);
            await store.SaveAsync(key, issued.Token, CancellationToken.None).ConfigureAwait(false);
        }
        lock (gate)
        {
            cached = issued;
        }
        return issued;
    }

    private async Task<AccessToken> FetchAsync(CreatorsApiCredentials current)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = current.ClientId,
            ["client_secret"] = current.ClientSecret,
            ["scope"] = current.Version.Scope,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, current.Version.GetTokenEndpoint());
        request.Content = current.Version.UsesLoginWithAmazon
            ? new StringContent(JsonSerializer.Serialize(fields, TokenJsonContext.Default.DictionaryStringString), Encoding.UTF8, "application/json")
            : new FormUrlEncodedContent(fields);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, CancellationToken.None).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            throw new TokenAcquisitionException("トークン発行元に接続できませんでした。", e);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new TokenAcquisitionException(string.Create(CultureInfo.InvariantCulture, $"トークン発行元が {(int)response.StatusCode} を返しました。"))
                {
                    StatusCode = (int)response.StatusCode,
                    ResponseBody = body,
                    RetryAfter = response.Headers.RetryAfter?.Delta,
                };
            }

            TokenResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize(body, TokenJsonContext.Default.TokenResponse);
            }
            catch (JsonException e)
            {
                throw new TokenAcquisitionException("トークン発行元の応答を読めませんでした。", e)
                {
                    StatusCode = (int)response.StatusCode,
                    ResponseBody = body,
                };
            }
            if (parsed?.AccessToken is not { } token)
            {
                throw new TokenAcquisitionException("トークン発行元の応答に access_token がありません。")
                {
                    StatusCode = (int)response.StatusCode,
                    ResponseBody = body,
                };
            }
            var lifetime = (parsed.ExpiresIn ?? DefaultLifetime) - ExpiryMargin;
            return new AccessToken(token, clock.UtcNow.AddSeconds(lifetime));
        }
    }
}
