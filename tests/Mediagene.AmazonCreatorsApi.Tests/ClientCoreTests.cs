using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

public sealed class AuthenticationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StubReply GetItemsOk => Stubs.Ok(Fixtures.Read("responses/get-items.json"));

    [Fact]
    public async Task LoginWithAmazonTokenRequestAndAuthorizationHeader()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens();
        using var client = Stubs.Client(api, tokens);
        await client.GetItemsAsync(Stubs.SampleRequest, Ct);

        var tokenRequest = Assert.Single(tokens.Requests);
        Assert.Equal("https://api.amazon.co.jp/auth/o2/token", tokenRequest.Uri?.ToString());
        Assert.Equal("application/json", tokenRequest.ContentType);
        var expected = JsonNode.Parse("""
            {"grant_type":"client_credentials","client_id":"client-id","client_secret":"s3cr&t","scope":"creatorsapi::default"}
            """);
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(tokenRequest.Body!)), tokenRequest.Body);

        var request = Assert.Single(api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://creatorsapi.amazon/catalog/v1/getItems", request.Uri?.ToString());
        Assert.Equal("Bearer token-1", request.Authorization);
        Assert.Equal("www.amazon.co.jp", request.Marketplace);
        Assert.Equal(CreatorsApiInfo.UserAgent, request.UserAgent);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Fixtures.Read("requests/get-items.json")), JsonNode.Parse(request.Body!)), request.Body);
    }

    [Fact]
    public async Task CognitoUsesFormBodyAndVersionedHeader()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens();
        using var client = Stubs.Client(api, tokens, version: CredentialVersion.CognitoFarEast);
        await client.GetItemsAsync(Stubs.SampleRequest, Ct);

        var tokenRequest = Assert.Single(tokens.Requests);
        Assert.Equal("https://creatorsapi.auth.us-west-2.amazoncognito.com/oauth2/token", tokenRequest.Uri?.ToString());
        Assert.Equal("application/x-www-form-urlencoded", tokenRequest.ContentType);
        Assert.Equal("grant_type=client_credentials&client_id=client-id&client_secret=s3cr%26t&scope=creatorsapi%2Fdefault", tokenRequest.Body);
        Assert.Equal("Bearer token-1, Version 2.3", Assert.Single(api.Requests).Authorization);
    }

    [Fact]
    public async Task ConcurrentRequestsShareOneTokenFetch()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = new StubHandler([Stubs.Ok(Stubs.Token1)], TimeSpan.FromMilliseconds(50));
        using var client = Stubs.Client(api, tokens);

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => client.GetItemsAsync(Stubs.SampleRequest, Ct)));

        Assert.Single(tokens.Requests);
        Assert.Equal(50, api.Requests.Count);
    }

    [Fact]
    public async Task TokenIsRenewedThirtySecondsBeforeExpiry()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens();
        var clock = new TestClock();
        using var client = Stubs.Client(api, tokens, clock);

        await client.GetItemsAsync(Stubs.SampleRequest, Ct);
        clock.Advance(TimeSpan.FromSeconds(3569));
        await client.GetItemsAsync(Stubs.SampleRequest, Ct);
        Assert.Single(tokens.Requests);

        clock.Advance(TimeSpan.FromSeconds(1));
        await client.GetItemsAsync(Stubs.SampleRequest, Ct);
        Assert.Equal(2, tokens.Requests.Count);
    }

    [Fact]
    public async Task StoredTokenSurvivesANewClient()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens();
        var clock = new TestClock();
        var store = new InMemoryTokenStore();

        using (var first = Stubs.Client(api, tokens, clock, store: store))
        {
            await first.GetItemsAsync(Stubs.SampleRequest, Ct);
        }
        using (var second = Stubs.Client(api, tokens, clock, store: store))
        {
            await second.GetItemsAsync(Stubs.SampleRequest, Ct);
        }
        Assert.Single(tokens.Requests);
    }

    [Fact]
    public async Task UnauthorizedRetriesOnceWithAFreshToken()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.Unauthorized, Stubs.Unauthorized), GetItemsOk);
        var tokens = Stubs.Tokens(Stubs.Ok(Stubs.Token1), Stubs.Ok(Stubs.Token2));
        using var client = Stubs.Client(api, tokens);

        var response = await client.GetItemsAsync(Stubs.SampleRequest, Ct);

        Assert.Equal("B000000001", response.Value.ItemsResult!.Items![0].Asin);
        Assert.Equal(2, tokens.Requests.Count);
        Assert.Equal("Bearer token-1", api.Requests[0].Authorization);
        Assert.Equal("Bearer token-2", api.Requests[1].Authorization);
        Assert.Equal(api.Requests[0].Body, api.Requests[1].Body);
    }

    [Fact]
    public async Task UnauthorizedTwiceSurfacesAsException()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.Unauthorized, Stubs.Unauthorized));
        var tokens = Stubs.Tokens();
        using var client = Stubs.Client(api, tokens);

        var error = await Assert.ThrowsAsync<UnauthorizedException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal("Token expired", error.Error?.Message);
        Assert.Equal(401, error.StatusCode);
        Assert.Equal(2, api.Requests.Count);
        Assert.Equal(2, tokens.Requests.Count);
    }

    [Fact]
    public async Task TokenEndpointThrottlingIsNotRetried()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens(new StubReply(HttpStatusCode.TooManyRequests, """{"error":"rate_exceeded"}""", RetryAfter: "300"));
        using var client = Stubs.Client(api, tokens);

        var error = await Assert.ThrowsAsync<TokenAcquisitionException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal(429, error.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(300), error.RetryAfter);
        Assert.Single(tokens.Requests);
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task UnsupportedVersionFailsBeforeAnyRequest()
    {
        var api = Stubs.Api(GetItemsOk);
        var tokens = Stubs.Tokens();
        using var client = Stubs.Client(api, tokens, version: new CredentialVersion("9.9"));

        var error = await Assert.ThrowsAsync<UnsupportedCredentialVersionException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal("9.9", error.Version);
        Assert.Empty(tokens.Requests);
    }
}

public sealed class RetryAndRateLimitTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StubReply GetItemsOk => Stubs.Ok(Fixtures.Read("responses/get-items.json"));

    [Fact]
    public async Task ThrottlingHonorsRetryAfterSeconds()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.TooManyRequests, Fixtures.Read("errors/throttle.json")), GetItemsOk);
        var clock = new TestClock();
        using var client = Stubs.Client(api, clock: clock);

        var response = await client.GetItemsAsync(Stubs.SampleRequest, Ct);

        Assert.NotEmpty(response.Value.ItemsResult!.Items!);
        Assert.Equal(TimeSpan.FromSeconds(3), Assert.Single(clock.Sleeps));
        Assert.Equal(2, api.Requests.Count);
    }

    [Fact]
    public async Task ServerErrorsBackOffExponentiallyThenFail()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.InternalServerError, Stubs.InternalError));
        var clock = new TestClock();
        using var client = Stubs.Client(api, clock: clock);

        var error = await Assert.ThrowsAsync<InternalServerException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal("Internal error", error.Error?.Message);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, clock.Sleeps);
        Assert.Equal(4, api.Requests.Count);
    }

    [Fact]
    public async Task TooLongRetryAfterIsReturnedInsteadOfWaiting()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.TooManyRequests,
            """{"type":"ThrottleException","message":"slow down","retryAfterSeconds":120}"""));
        var clock = new TestClock();
        using var client = Stubs.Client(api, clock: clock);

        var error = await Assert.ThrowsAsync<ThrottleException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal(TimeSpan.FromSeconds(120), error.RetryAfter);
        Assert.Empty(clock.Sleeps);
        Assert.Single(api.Requests);
    }

    [Fact]
    public async Task RequestsAreSpacedByTheRateLimit()
    {
        var api = Stubs.Api(GetItemsOk);
        var clock = new TestClock();
        using var client = Stubs.Client(api, clock: clock, requestsPerSecond: 2);

        for (var i = 0; i < 3; i++)
        {
            await client.GetItemsAsync(Stubs.SampleRequest, Ct);
        }

        Assert.Equal(new[] { TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(500) }, clock.Sleeps);
    }

    [Fact]
    public async Task PartialErrorsStayInTheValueAndFetchTimeIsStamped()
    {
        var api = Stubs.Api(GetItemsOk);
        var clock = new TestClock();
        using var client = Stubs.Client(api, clock: clock);

        var response = await client.GetItemsAsync(Stubs.SampleRequest, Ct);

        Assert.Equal("ItemNotAccessible", response.Value.Errors![0].Code);
        Assert.Equal(clock.Now, response.FetchedAt);
    }

    [Fact]
    public async Task CancellationStopsTheRetryWait()
    {
        var api = Stubs.Api(new StubReply(HttpStatusCode.InternalServerError, Stubs.InternalError));
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = new SdkClock(() => DateTimeOffset.UtcNow, async (_, cancellationToken) =>
        {
            waiting.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        });
        using var client = new CreatorsApiClient(
            new CreatorsApiOptions { RequestsPerSecond = null },
            new StaticCredentialProvider(new CreatorsApiCredentials("id", "secret", CredentialVersion.LwaFarEast)),
            null,
            api,
            Stubs.Tokens(),
            clock);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        var call = client.GetItemsAsync(Stubs.SampleRequest, cancellation.Token);
        await waiting.Task.WaitAsync(Ct);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.Single(api.Requests);
    }
}

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddCreatorsApiResolvesAClient()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICredentialProvider>(
            new StaticCredentialProvider(new CreatorsApiCredentials("id", "secret", CredentialVersion.LwaFarEast)));
        services.AddCreatorsApi(o => o.RequestsPerSecond = 2);

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<ICreatorsApiClient>();

        Assert.IsType<CreatorsApiClient>(client);
        Assert.Same(provider.GetRequiredService<TokenManager>(), provider.GetRequiredService<TokenManager>());
    }
}

public sealed class DpapiTokenStoreTests
{
    [Fact]
    public async Task RoundTrip()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("DPAPI は Windows だけで使える。");
            return;
        }
        var directory = Path.Combine(Path.GetTempPath(), "dpapi-token-store-" + Guid.NewGuid().ToString("N"));
        var store = new DpapiTokenStore(directory);
        var token = new AccessToken("token", new DateTimeOffset(2027, 1, 15, 0, 0, 0, TimeSpan.Zero));
        var ct = TestContext.Current.CancellationToken;

        await store.SaveAsync("3.3/client", token, ct);
        Assert.Equal(token, await store.LoadAsync("3.3/client", ct));
        Assert.DoesNotContain("token", File.ReadAllText(Directory.GetFiles(directory).Single()), StringComparison.Ordinal);

        await store.RemoveAsync("3.3/client", ct);
        Assert.Null(await store.LoadAsync("3.3/client", ct));
        Directory.Delete(directory, recursive: true);
    }
}
