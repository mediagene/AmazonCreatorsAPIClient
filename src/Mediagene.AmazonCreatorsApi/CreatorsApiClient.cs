using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>応答の値と、SDK が付けた取得時刻。API の応答には取得時刻が含まれない。</summary>
/// <param name="Value">応答の本文。</param>
/// <param name="FetchedAt">応答を受け取った時刻。</param>
public sealed record ApiResponse<T>(T Value, DateTimeOffset FetchedAt);

/// <summary>Creators API のクライアント。</summary>
/// <remarks>200 応答の <c>Errors</c>（ItemNotAccessible など一部の失敗）は例外にせず、値に残す。</remarks>
public interface ICreatorsApiClient
{
    /// <summary>ASIN を指定して商品情報を取る（最大 10 件）。</summary>
    Task<ApiResponse<GetItemsResponseContent>> GetItemsAsync(GetItemsRequestContent request, CancellationToken cancellationToken = default);

    /// <summary>キーワードなどで商品を探す。</summary>
    Task<ApiResponse<SearchItemsResponseContent>> SearchItemsAsync(SearchItemsRequestContent request, CancellationToken cancellationToken = default);

    /// <summary>バリエーション（サイズ違い、色違い）を取る。</summary>
    Task<ApiResponse<GetVariationsResponseContent>> GetVariationsAsync(GetVariationsRequestContent request, CancellationToken cancellationToken = default);

    /// <summary>カテゴリ（BrowseNode）を取る。</summary>
    Task<ApiResponse<GetBrowseNodesResponseContent>> GetBrowseNodesAsync(GetBrowseNodesRequestContent request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Creators API のクライアント。認証（単一飛行のトークン更新と 401 の再試行）、レート制限、
/// 429 / 500 の再試行、エラーの型付けを引き受ける。
/// </summary>
/// <remarks>
/// DI を使うなら <see cref="CreatorsApiServiceCollectionExtensions.AddCreatorsApi"/>、
/// 使わないなら <see cref="CreatorsApiClient(CreatorsApiOptions, ICredentialProvider, ITokenStore?)"/> で作る。
/// </remarks>
public sealed class CreatorsApiClient : ICreatorsApiClient, IDisposable
{
    private readonly HttpClient http;
    private readonly HttpClient? ownedTokenHttp;
    private readonly bool ownsHttp;
    private readonly string marketplace;
    private readonly SdkClock clock;

    /// <summary>DI の型付きクライアントとして作る。ハンドラーは <c>AddCreatorsApi</c> が組む。</summary>
    [ActivatorUtilitiesConstructor]
    public CreatorsApiClient(HttpClient httpClient, IOptions<CreatorsApiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        http = httpClient;
        marketplace = options.Value.Marketplace;
        clock = SdkClock.System;
        http.DefaultRequestHeaders.UserAgent.TryParseAdd(CreatorsApiInfo.UserAgent);
    }

    /// <summary>DI を使わずに作る。HTTP の接続はこのクライアントが持ち、<see cref="Dispose"/> で閉じる。</summary>
    /// <param name="options">設定。</param>
    /// <param name="credentialProvider">資格情報。</param>
    /// <param name="tokenStore">トークンの保存先。省略するとメモリ。Windows では <see cref="DpapiTokenStore"/> を渡すと、起動のたびの再発行を避けられる。</param>
    public CreatorsApiClient(CreatorsApiOptions options, ICredentialProvider credentialProvider, ITokenStore? tokenStore = null)
        : this(options, credentialProvider, tokenStore, new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) }, null, SdkClock.System)
    {
    }

    /// <summary>送信口と時計を差し替えて作る。テスト用。</summary>
    internal CreatorsApiClient(
        CreatorsApiOptions options,
        ICredentialProvider credentialProvider,
        ITokenStore? tokenStore,
        HttpMessageHandler apiHandler,
        HttpMessageHandler? tokenHandler,
        SdkClock clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(credentialProvider);
        ownedTokenHttp = tokenHandler is null ? new HttpClient() : new HttpClient(tokenHandler, disposeHandler: false);
        var tokens = new TokenManager(credentialProvider, tokenStore ?? new InMemoryTokenStore(), ownedTokenHttp, clock);
        http = new HttpClient(CreatePipeline(options, tokens, new RateLimiter(options.RequestsPerSecond, clock), clock, apiHandler), disposeHandler: true)
        {
            BaseAddress = options.BaseAddress,
        };
        http.DefaultRequestHeaders.UserAgent.TryParseAdd(CreatorsApiInfo.UserAgent);
        ownsHttp = true;
        marketplace = options.Marketplace;
        this.clock = clock;
    }

    /// <summary>外側から 再試行 → レート制限 → 認証 の順に重ねる。再試行の 1 回ごとにレート制限と認証を通す。</summary>
    internal static DelegatingHandler CreatePipeline(
        CreatorsApiOptions options, TokenManager tokens, RateLimiter limiter, SdkClock clock, HttpMessageHandler inner) =>
        new RetryHandler(options.MaxRetries, options.MaxRetryDelay, options.BaseRetryDelay, clock)
        {
            InnerHandler = new RateLimitHandler(limiter)
            {
                InnerHandler = new AuthHandler(tokens) { InnerHandler = inner },
            },
        };

    /// <inheritdoc/>
    public Task<ApiResponse<GetItemsResponseContent>> GetItemsAsync(GetItemsRequestContent request, CancellationToken cancellationToken = default) =>
        SendAsync(CreatorsOperations.GetItems, request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<SearchItemsResponseContent>> SearchItemsAsync(SearchItemsRequestContent request, CancellationToken cancellationToken = default) =>
        SendAsync(CreatorsOperations.SearchItems, request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<GetVariationsResponseContent>> GetVariationsAsync(GetVariationsRequestContent request, CancellationToken cancellationToken = default) =>
        SendAsync(CreatorsOperations.GetVariations, request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<GetBrowseNodesResponseContent>> GetBrowseNodesAsync(GetBrowseNodesRequestContent request, CancellationToken cancellationToken = default) =>
        SendAsync(CreatorsOperations.GetBrowseNodes, request, cancellationToken);

    private async Task<ApiResponse<TResponse>> SendAsync<TRequest, TResponse>(
        CreatorsOperation<TRequest, TResponse> operation, TRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(operation.Path, UriKind.Relative))
        {
            Content = JsonContent.Create(request, operation.RequestTypeInfo),
        };
        message.Headers.Add("x-marketplace", marketplace);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            throw new CreatorsApiTransportException("Creators API に接続できませんでした。", e);
        }

        using (response)
        {
            var fetchedAt = clock.UtcNow;
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var value = await response.Content.ReadFromJsonAsync(operation.ResponseTypeInfo, cancellationToken).ConfigureAwait(false)
                        ?? throw new CreatorsApiDecodingException("応答の本文が空でした。") { StatusCode = (int)response.StatusCode };
                    return new ApiResponse<TResponse>(value, fetchedAt);
                }
                catch (JsonException e)
                {
                    throw new CreatorsApiDecodingException("応答の本文を読めませんでした。", e) { StatusCode = (int)response.StatusCode };
                }
            }
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw ToException(response, body);
        }
    }

    internal static CreatorsApiException ToException(HttpResponseMessage response, string body)
    {
        var status = (int)response.StatusCode;
        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest:
                var validation = TryParse(body, CreatorsApiJsonContext.Default.ValidationExceptionResponseContent);
                return new ValidationException(MessageOf(validation?.Message, status)) { StatusCode = status, ResponseBody = body, Error = validation };
            case HttpStatusCode.Unauthorized:
                var unauthorized = TryParse(body, CreatorsApiJsonContext.Default.UnauthorizedExceptionResponseContent);
                return new UnauthorizedException(MessageOf(unauthorized?.Message, status)) { StatusCode = status, ResponseBody = body, Error = unauthorized };
            case HttpStatusCode.Forbidden:
                var denied = TryParse(body, CreatorsApiJsonContext.Default.AccessDeniedExceptionResponseContent);
                return new AccessDeniedException(MessageOf(denied?.Message, status)) { StatusCode = status, ResponseBody = body, Error = denied };
            case HttpStatusCode.NotFound:
                var notFound = TryParse(body, CreatorsApiJsonContext.Default.ResourceNotFoundExceptionResponseContent);
                return new ResourceNotFoundException(MessageOf(notFound?.Message, status)) { StatusCode = status, ResponseBody = body, Error = notFound };
            case HttpStatusCode.TooManyRequests:
                var throttle = TryParse(body, CreatorsApiJsonContext.Default.ThrottleExceptionResponseContent);
                return new ThrottleException(MessageOf(throttle?.Message, status))
                {
                    StatusCode = status,
                    ResponseBody = body,
                    Error = throttle,
                    RetryAfter = RetryHandler.RetryAfter(response, body),
                };
            case HttpStatusCode.InternalServerError:
                var internalError = TryParse(body, CreatorsApiJsonContext.Default.InternalServerExceptionResponseContent);
                return new InternalServerException(MessageOf(internalError?.Message, status)) { StatusCode = status, ResponseBody = body, Error = internalError };
            default:
                return new CreatorsApiException(MessageOf(null, status)) { StatusCode = status, ResponseBody = body };
        }
    }

    private static string MessageOf(string? message, int status) =>
        message ?? string.Create(CultureInfo.InvariantCulture, $"Creators API が {status} を返しました。");

    private static T? TryParse<T>(string body, JsonTypeInfo<T> typeInfo) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(body, typeInfo);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>このクライアントが作った HTTP の接続を閉じる。DI から受け取った <see cref="HttpClient"/> は閉じない。</summary>
    public void Dispose()
    {
        if (ownsHttp)
        {
            http.Dispose();
            ownedTokenHttp?.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
