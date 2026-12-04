using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

/// <summary>
/// 4 操作とエラー 6 種を、共通フィクスチャのままクライアント全体（認証・レート制限・再試行・変換）に通す。
/// Swift 版の ClientFixtureTests と同じ表。
/// </summary>
public sealed class ClientFixtureTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static T Decode<T>(string path, JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.Deserialize(Fixtures.Read(path), typeInfo)!;

    private static async Task<(TResponse Value, RecordedRequest Request)> RoundTripAsync<TRequest, TResponse>(
        string name,
        JsonTypeInfo<TRequest> requestType,
        Func<CreatorsApiClient, TRequest, Task<ApiResponse<TResponse>>> call)
    {
        var api = Stubs.Api(Stubs.Ok(Fixtures.Read($"responses/{name}.json")));
        using var client = Stubs.Client(api);

        var response = await call(client, Decode($"requests/{name}.json", requestType));

        var request = Assert.Single(api.Requests);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(Fixtures.Read($"requests/{name}.json")), JsonNode.Parse(request.Body!)),
            request.Body);
        Assert.Equal("Bearer token-1", request.Authorization);
        Assert.Equal("www.amazon.co.jp", request.Marketplace);
        return (response.Value, request);
    }

    [Fact]
    public async Task GetItemsGoesThroughClient()
    {
        var (value, request) = await RoundTripAsync(
            "get-items",
            CreatorsApiJsonContext.Default.GetItemsRequestContent,
            (client, body) => client.GetItemsAsync(body, Ct));

        Assert.Equal("https://creatorsapi.amazon/catalog/v1/getItems", request.Uri?.ToString());
        Assert.Equal("B000000001", value.ItemsResult!.Items![0].Asin);
    }

    [Fact]
    public async Task SearchItemsGoesThroughClient()
    {
        var (value, request) = await RoundTripAsync(
            "search-items",
            CreatorsApiJsonContext.Default.SearchItemsRequestContent,
            (client, body) => client.SearchItemsAsync(body, Ct));

        Assert.Equal("https://creatorsapi.amazon/catalog/v1/searchItems", request.Uri?.ToString());
        Assert.Equal(123, value.SearchResult!.TotalResultCount);
        Assert.Equal(2, value.SearchResult.Items!.Count);
    }

    [Fact]
    public async Task GetVariationsGoesThroughClient()
    {
        var (value, request) = await RoundTripAsync(
            "get-variations",
            CreatorsApiJsonContext.Default.GetVariationsRequestContent,
            (client, body) => client.GetVariationsAsync(body, Ct));

        Assert.Equal("https://creatorsapi.amazon/catalog/v1/getVariations", request.Uri?.ToString());
        Assert.Equal(12, value.VariationsResult!.VariationSummary!.VariationCount);
    }

    [Fact]
    public async Task GetBrowseNodesGoesThroughClient()
    {
        var (value, request) = await RoundTripAsync(
            "get-browse-nodes",
            CreatorsApiJsonContext.Default.GetBrowseNodesRequestContent,
            (client, body) => client.GetBrowseNodesAsync(body, Ct));

        Assert.Equal("https://creatorsapi.amazon/catalog/v1/getBrowseNodes", request.Uri?.ToString());
        Assert.Single(value.BrowseNodesResult!.BrowseNodes!);
        // 一部の ID だけ失敗した応答は 200 のまま返り、例外にはしない。
        Assert.Equal("InvalidParameterValue", Assert.Single(value.Errors!).Code);
    }

    private static async Task<TException> FailWithAsync<TException>(HttpStatusCode status, string fixture, TestClock clock, int expectedAttempts)
        where TException : CreatorsApiException
    {
        var api = Stubs.Api(new StubReply(status, Fixtures.Read($"errors/{fixture}.json")));
        using var client = Stubs.Client(api, clock: clock);

        var error = await Assert.ThrowsAsync<TException>(() => client.GetItemsAsync(Stubs.SampleRequest, Ct));

        Assert.Equal((int)status, error.StatusCode);
        Assert.Equal(expectedAttempts, api.Requests.Count);
        return error;
    }

    [Fact]
    public async Task ValidationFixtureBecomesValidationException()
    {
        var error = await FailWithAsync<ValidationException>(HttpStatusCode.BadRequest, "validation", new TestClock(), 1);
        Assert.Equal(ValidationExceptionReason.FieldValidationFailed, error.Error?.Reason);
        Assert.Equal("itemIds", Assert.Single(error.Error!.FieldList!).Name);
    }

    [Fact]
    public async Task UnauthorizedFixtureBecomesUnauthorizedExceptionAfterOneReissue()
    {
        var error = await FailWithAsync<UnauthorizedException>(HttpStatusCode.Unauthorized, "unauthorized", new TestClock(), 2);
        Assert.Equal(UnauthorizedExceptionReason.TokenExpired, error.Error?.Reason);
    }

    [Fact]
    public async Task AccessDeniedFixtureBecomesAccessDeniedException()
    {
        var error = await FailWithAsync<AccessDeniedException>(HttpStatusCode.Forbidden, "access-denied", new TestClock(), 1);
        Assert.Equal(AccessDeniedReason.AssociateNotEligible, error.Error?.Reason);
    }

    [Fact]
    public async Task NotFoundFixtureBecomesResourceNotFoundException()
    {
        var error = await FailWithAsync<ResourceNotFoundException>(HttpStatusCode.NotFound, "not-found", new TestClock(), 1);
        Assert.Equal("B000000099", error.Error?.ResourceId);
    }

    [Fact]
    public async Task ThrottleFixtureIsRetriedWithBodyDelayThenThrown()
    {
        var clock = new TestClock();
        var error = await FailWithAsync<ThrottleException>(HttpStatusCode.TooManyRequests, "throttle", clock, 4);
        Assert.Equal(TimeSpan.FromSeconds(3), error.RetryAfter);
        Assert.Equal(3, clock.Sleeps.Count(s => s == TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public async Task InternalServerFixtureIsRetriedThenThrown()
    {
        var error = await FailWithAsync<InternalServerException>(HttpStatusCode.InternalServerError, "internal-server", new TestClock(), 4);
        Assert.Equal("An internal error occurred.", error.Error?.Message);
    }
}
