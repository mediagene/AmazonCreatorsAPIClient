namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// クライアント側のレート制限。要求の送出時刻を一定間隔に並べる。
/// </summary>
/// <remarks>
/// 待つ前に枠を予約するので、同時に呼ばれても順番が入れ替わらない。Swift 版と同じ方式にしてあり、
/// 両 SDK で同じテスト表が使える。
/// </remarks>
internal sealed class RateLimiter(double? requestsPerSecond, SdkClock clock)
{
    private readonly TimeSpan? interval = requestsPerSecond > 0 ? TimeSpan.FromSeconds(1 / requestsPerSecond.Value) : null;
    private readonly Lock gate = new();
    private DateTimeOffset nextSlot = DateTimeOffset.MinValue;

    public Task AcquireAsync(CancellationToken cancellationToken)
    {
        if (interval is not { } step)
        {
            return Task.CompletedTask;
        }
        TimeSpan wait;
        lock (gate)
        {
            var now = clock.UtcNow;
            var slot = now > nextSlot ? now : nextSlot;
            nextSlot = slot + step;
            wait = slot - now;
        }
        return wait > TimeSpan.Zero ? clock.Delay(wait, cancellationToken) : Task.CompletedTask;
    }
}
