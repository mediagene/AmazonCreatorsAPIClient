using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

/// <summary>Swift 版の SharedFixtureTests と同じ表。fixtures/ の JSON を両言語で同じように読めることを確かめる。</summary>
public sealed class SharedFixtureTests
{
    private static readonly string[] SizeValues = ["S", "M", "L"];

    private static T Decode<T>(string path, JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.Deserialize(Fixtures.Read(path), typeInfo)!;

    private static void AssertSerializesTo<T>(T value, JsonTypeInfo<T> typeInfo, string path)
    {
        var json = JsonSerializer.Serialize(value, typeInfo);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Fixtures.Read(path)), JsonNode.Parse(json)), json);
    }

    [Fact]
    public void SearchItemsResponseDecodesResultsReviewsAndRefinements()
    {
        var result = Decode("responses/search-items.json", CreatorsApiJsonContext.Default.SearchItemsResponseContent).SearchResult!;

        Assert.Equal(123, result.TotalResultCount);
        Assert.Equal("https://www.amazon.co.jp/s?k=example&tag=example-22", result.SearchUrl);
        Assert.Equal(2, result.Items!.Count);
        var first = result.Items[0];
        Assert.Equal("イヤホン A", first.ItemInfo!.Title!.DisplayValue);
        Assert.Equal(1520, first.CustomerReviews!.Count);
        Assert.Equal(4.3, first.CustomerReviews.StarRating!.Value);
        Assert.Equal(30d, first.OffersV2!.Listings![0].Price!.Savings!.Percentage);
        Assert.Null(result.Items[1].OffersV2);
        Assert.Equal("Electronics", result.SearchRefinements!.SearchIndex!.Bins![0].Id);
        Assert.Equal("Brand", result.SearchRefinements.OtherRefinements![0].Id);
    }

    [Fact]
    public void GetVariationsResponseDecodesSummaryAndAttributes()
    {
        var result = Decode("responses/get-variations.json", CreatorsApiJsonContext.Default.GetVariationsResponseContent).VariationsResult!;

        var summary = result.VariationSummary!;
        Assert.Equal(3, summary.PageCount);
        Assert.Equal(12, summary.VariationCount);
        Assert.Equal(1980d, summary.Price!.LowestPrice!.Amount);
        Assert.Equal(2480d, summary.Price.HighestPrice!.Amount);
        Assert.Equal(SizeValues, summary.VariationDimensions![1].Values!);

        var item = result.Items![1];
        Assert.Equal("B000000020", item.ParentAsin);
        Assert.Equal("黒", item.VariationAttributes![0].Value);
    }

    [Fact]
    public void GetBrowseNodesResponseDecodesHierarchyAndPartialErrors()
    {
        var response = Decode("responses/get-browse-nodes.json", CreatorsApiJsonContext.Default.GetBrowseNodesResponseContent);

        var node = Assert.Single(response.BrowseNodesResult!.BrowseNodes!);
        Assert.False(node.IsRoot);
        Assert.Equal(3, node.SalesRank);
        Assert.Equal("家電＆カメラ", node.Ancestor!.Ancestor!.DisplayName);
        Assert.Null(node.Ancestor.Ancestor.Ancestor);
        Assert.Equal("ワイヤレスイヤホン", node.Children![0].DisplayName);
        Assert.Equal("InvalidParameterValue", Assert.Single(response.Errors!).Code);
    }

    [Fact]
    public void SearchItemsRequestSerializesToExpectedJson()
    {
        var request = new SearchItemsRequestContent
        {
            PartnerTag = "example-22",
            Keywords = "ワイヤレスイヤホン",
            SearchIndex = "Electronics",
            ItemCount = 10,
            ItemPage = 1,
            SortBy = SortBy.PriceLowToHigh,
            MinSavingPercent = 20,
            DeliveryFlags = [DeliveryFlag.Prime],
            Resources =
            [
                SearchItemsResource.ItemInfoTitle,
                SearchItemsResource.CustomerReviewsStarRating,
                SearchItemsResource.OffersV2ListingsPrice,
                SearchItemsResource.SearchRefinements,
            ],
        };
        AssertSerializesTo(request, CreatorsApiJsonContext.Default.SearchItemsRequestContent, "requests/search-items.json");
    }

    [Fact]
    public void GetVariationsRequestSerializesToExpectedJson()
    {
        var request = new GetVariationsRequestContent
        {
            PartnerTag = "example-22",
            Asin = "B000000020",
            Condition = Condition.Any,
            VariationCount = 5,
            VariationPage = 1,
            Resources =
            [
                GetVariationsResource.ItemInfoTitle,
                GetVariationsResource.VariationSummaryPriceLowestPrice,
                GetVariationsResource.VariationSummaryPriceHighestPrice,
                GetVariationsResource.VariationSummaryVariationDimension,
            ],
        };
        AssertSerializesTo(request, CreatorsApiJsonContext.Default.GetVariationsRequestContent, "requests/get-variations.json");
    }

    [Fact]
    public void GetBrowseNodesRequestSerializesToExpectedJson()
    {
        var request = new GetBrowseNodesRequestContent
        {
            PartnerTag = "example-22",
            BrowseNodeIds = ["1000000001", "1000000099"],
            LanguagesOfPreference = ["ja_JP"],
            Resources = [GetBrowseNodesResource.BrowseNodesAncestor, GetBrowseNodesResource.BrowseNodesChildren],
        };
        AssertSerializesTo(request, CreatorsApiJsonContext.Default.GetBrowseNodesRequestContent, "requests/get-browse-nodes.json");
    }

    [Fact]
    public void ErrorBodiesDecode()
    {
        var validation = Decode("errors/validation.json", CreatorsApiJsonContext.Default.ValidationExceptionResponseContent);
        Assert.Equal(ValidationExceptionReason.FieldValidationFailed, validation.Reason);
        Assert.Equal("itemIds", Assert.Single(validation.FieldList!).Name);

        var unauthorized = Decode("errors/unauthorized.json", CreatorsApiJsonContext.Default.UnauthorizedExceptionResponseContent);
        Assert.Equal(UnauthorizedExceptionReason.TokenExpired, unauthorized.Reason);

        var denied = Decode("errors/access-denied.json", CreatorsApiJsonContext.Default.AccessDeniedExceptionResponseContent);
        Assert.Equal(AccessDeniedReason.AssociateNotEligible, denied.Reason);

        var notFound = Decode("errors/not-found.json", CreatorsApiJsonContext.Default.ResourceNotFoundExceptionResponseContent);
        Assert.Equal("B000000099", notFound.ResourceId);
        Assert.Equal("Item", notFound.ResourceType);

        var internalError = Decode("errors/internal-server.json", CreatorsApiJsonContext.Default.InternalServerExceptionResponseContent);
        Assert.Equal("An internal error occurred.", internalError.Message);
    }
}
