namespace Mediagene.AmazonCreatorsApi;

/// <summary>現在時刻と待機。テストで時間を進めるために差し替える。</summary>
internal sealed class SdkClock(Func<DateTimeOffset> now, Func<TimeSpan, CancellationToken, Task> delay)
{
    /// <summary>実時間。待機は <see cref="Task.Delay(TimeSpan, CancellationToken)"/> なので、キャンセルにすぐ反応する。</summary>
    public static SdkClock System { get; } = new(() => DateTimeOffset.UtcNow, Task.Delay);

    public DateTimeOffset UtcNow => now();

    public Task Delay(TimeSpan duration, CancellationToken cancellationToken) => delay(duration, cancellationToken);
}
