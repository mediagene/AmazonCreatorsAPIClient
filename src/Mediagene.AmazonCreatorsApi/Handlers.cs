using System.Net;
using System.Text.Json;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// 429 と 500 を指数バックオフで再試行する。<c>retryAfterSeconds</c>（または <c>Retry-After</c>）があればそれに従う。
/// 待ち時間が上限を超えるときは待たずに返し、呼び出し側に判断を任せる。
/// </summary>
internal sealed class RetryHandler(int maxRetries, TimeSpan maxDelay, TimeSpan baseDelay, SdkClock clock) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!IsRetryable(response.StatusCode) || attempt >= maxRetries)
            {
                return response;
            }
            // retryAfterSeconds を読むために本文を読む。内容はバッファされるので、返すときも読み直せる。
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var delay = RetryAfter(response, body) ?? baseDelay * Math.Pow(2, attempt);
            if (delay > maxDelay)
            {
                return response;
            }
            response.Dispose();
            await clock.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsRetryable(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError;

    internal static TimeSpan? RetryAfter(HttpResponseMessage response, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("retryAfterSeconds", out var seconds)
                && seconds.TryGetDouble(out var value))
            {
                return TimeSpan.FromSeconds(value);
            }
        }
        catch (JsonException)
        {
        }
        return response.Headers.RetryAfter?.Delta;
    }
}

/// <summary>送出の間隔を <see cref="RateLimiter"/> で揃える。再試行の 1 回ごとにも効く。</summary>
internal sealed class RateLimitHandler(RateLimiter limiter) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await limiter.AcquireAsync(cancellationToken).ConfigureAwait(false);
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Authorization ヘッダーを付ける。401 を受けたらトークンを捨て、1 回だけ取り直して再送する。</summary>
internal sealed class AuthHandler(TokenManager tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var issued = await tokens.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = issued.Authorization;
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }
        response.Dispose();
        await tokens.InvalidateAsync(issued, cancellationToken).ConfigureAwait(false);
        var renewed = await tokens.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = renewed.Authorization;
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
