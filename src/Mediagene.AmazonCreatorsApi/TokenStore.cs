using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>発行済みのアクセストークン。</summary>
/// <param name="Value">トークン。</param>
/// <param name="ExpiresAt">発行元の寿命から 30 秒の余裕を引いた失効時刻。</param>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt)
{
    /// <summary>指定時刻にまだ使えるか。</summary>
    public bool IsValidAt(DateTimeOffset now) => now < ExpiresAt;

    /// <summary>ログに秘密が漏れないよう、トークンは伏せる。</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"AccessToken {{ Value = <redacted>, ExpiresAt = {ExpiresAt:O} }}");
}

/// <summary>
/// トークンの保存先。アプリを起動し直すたびにトークンを発行し直さずに済むよう、有効期限付きで永続化する。
/// </summary>
/// <remarks>
/// <c>key</c> は資格情報のバージョンとクライアント ID から作るので、資格情報が変われば別のトークンになる。
/// 保存に失敗しても例外を投げないこと。トークンは取り直せばよい。
/// </remarks>
public interface ITokenStore
{
    /// <summary>保存済みのトークンを返す。無ければ null。</summary>
    ValueTask<AccessToken?> LoadAsync(string key, CancellationToken cancellationToken);

    /// <summary>トークンを保存する。</summary>
    ValueTask SaveAsync(string key, AccessToken token, CancellationToken cancellationToken);

    /// <summary>トークンを消す。</summary>
    ValueTask RemoveAsync(string key, CancellationToken cancellationToken);
}

/// <summary>プロセス内だけで持つ既定の実装。</summary>
public sealed class InMemoryTokenStore : ITokenStore
{
    private readonly ConcurrentDictionary<string, AccessToken> tokens = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public ValueTask<AccessToken?> LoadAsync(string key, CancellationToken cancellationToken) =>
        ValueTask.FromResult(tokens.TryGetValue(key, out var token) ? token : null);

    /// <inheritdoc/>
    public ValueTask SaveAsync(string key, AccessToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        tokens[key] = token;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken)
    {
        tokens.TryRemove(key, out _);
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// DPAPI（現在のユーザー）で暗号化したファイルにトークンを保存する Windows 向けの実装。
/// </summary>
/// <remarks>読み書きの失敗は握りつぶす。保存できないことで API 呼び出しを止めない。</remarks>
[SupportedOSPlatform("windows")]
public sealed class DpapiTokenStore : ITokenStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Mediagene.AmazonCreatorsApi.Token");

    /// <summary>保存先のディレクトリ。</summary>
    public string Directory { get; }

    /// <summary>
    /// 保存先を指定して作る。省略すると <c>%LOCALAPPDATA%\Mediagene\AmazonCreatorsApi\Tokens</c>。
    /// </summary>
    public DpapiTokenStore(string? directory = null)
    {
        Directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Mediagene", "AmazonCreatorsApi", "Tokens");
    }

    /// <inheritdoc/>
    public async ValueTask<AccessToken?> LoadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var path = PathFor(key);
            if (!File.Exists(path))
            {
                return null;
            }
            var encrypted = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            var json = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize(json, TokenJsonContext.Default.AccessToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(string key, AccessToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var json = JsonSerializer.SerializeToUtf8Bytes(token, TokenJsonContext.Default.AccessToken);
            var encrypted = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
            await File.WriteAllBytesAsync(PathFor(key), encrypted, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
        }
    }

    /// <inheritdoc/>
    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            File.Delete(PathFor(key));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return ValueTask.CompletedTask;
    }

    private string PathFor(string key) =>
        Path.Combine(Directory, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".token");
}
