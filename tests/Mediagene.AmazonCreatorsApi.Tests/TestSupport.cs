using System.Net;
using System.Text;

namespace Mediagene.AmazonCreatorsApi.Tests;

/// <summary>呼ばれた分だけ進む時計。待機は記録して時刻を進めるだけで、実時間を使わない。</summary>
internal sealed class TestClock
{
    private readonly Lock gate = new();
    private readonly List<TimeSpan> sleeps = [];
    private DateTimeOffset now = new(2027, 1, 15, 0, 0, 0, TimeSpan.Zero);

    public DateTimeOffset Now
    {
        get { lock (gate) { return now; } }
    }

    public IReadOnlyList<TimeSpan> Sleeps
    {
        get { lock (gate) { return [.. sleeps]; } }
    }

    public void Advance(TimeSpan by)
    {
        lock (gate)
        {
            now += by;
        }
    }

    public SdkClock ToSdkClock() => new(() => Now, (delay, cancellationToken) =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            sleeps.Add(delay);
            now += delay;
        }
        return Task.CompletedTask;
    });
}

internal sealed record StubReply(HttpStatusCode Status, string Body, string? RetryAfter = null);

internal sealed record RecordedRequest(HttpMethod Method, Uri? Uri, string? Authorization, string? Marketplace, string? UserAgent, string? ContentType, string? Body);

/// <summary>応答を順に返し、最後の 1 つは繰り返すスタブ。</summary>
internal sealed class StubHandler(IReadOnlyList<StubReply> replies, TimeSpan? delay = null) : HttpMessageHandler
{
    private readonly Lock gate = new();
    private readonly Queue<StubReply> queue = new(replies);
    private readonly List<RecordedRequest> received = [];

    public IReadOnlyList<RecordedRequest> Requests
    {
        get { lock (gate) { return [.. received]; } }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        StubReply reply;
        lock (gate)
        {
            received.Add(new RecordedRequest(
                request.Method,
                request.RequestUri,
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("x-marketplace", out var marketplace) ? string.Join(",", marketplace) : null,
                request.Headers.UserAgent.ToString(),
                request.Content?.Headers.ContentType?.MediaType,
                body));
            reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        }
        if (delay is { } wait)
        {
            await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
        }
        var response = new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
        if (reply.RetryAfter is not null)
        {
            response.Headers.TryAddWithoutValidation("Retry-After", reply.RetryAfter);
        }
        return response;
    }
}

internal static class Stubs
{
    public const string Token1 = """{"access_token":"token-1","token_type":"bearer","expires_in":3600}""";
    public const string Token2 = """{"access_token":"token-2","token_type":"bearer","expires_in":3600}""";
    public const string Unauthorized = """{"type":"UnauthorizedException","message":"Token expired","reason":"TokenExpired"}""";
    public const string InternalError = """{"type":"InternalServerException","message":"Internal error"}""";

    public static StubReply Ok(string body) => new(HttpStatusCode.OK, body);

    public static StubHandler Api(params StubReply[] replies) => new(replies);

    public static StubHandler Tokens(params StubReply[] replies) =>
        new(replies.Length == 0 ? new[] { Ok(Token1) } : replies);

    public static GetItemsRequestContent SampleRequest => new()
    {
        PartnerTag = "example-22",
        ItemIds = ["B000000001", "B000000002"],
        Condition = Condition.New,
        Resources =
        [
            GetItemsResource.ImagesPrimaryMedium,
            GetItemsResource.ItemInfoTitle,
            GetItemsResource.OffersV2ListingsPrice,
            GetItemsResource.OffersV2ListingsAvailability,
            GetItemsResource.OffersV2ListingsDealDetails,
        ],
    };

    public static CreatorsApiClient Client(
        StubHandler api,
        StubHandler? tokens = null,
        TestClock? clock = null,
        CredentialVersion? version = null,
        ITokenStore? store = null,
        double? requestsPerSecond = null) =>
        new(
            new CreatorsApiOptions { RequestsPerSecond = requestsPerSecond },
            new StaticCredentialProvider(new CreatorsApiCredentials("client-id", "s3cr&t", version ?? CredentialVersion.LwaFarEast)),
            store,
            api,
            tokens ?? Tokens(),
            (clock ?? new TestClock()).ToSdkClock());
}
