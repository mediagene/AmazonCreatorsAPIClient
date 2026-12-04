using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

public sealed class ModelSerializationTests
{
    [Fact]
    public void GetItemsResponseDecodesPricesDealsAndPartialErrors()
    {
        var response = JsonSerializer.Deserialize(
            Fixtures.Read("responses/get-items.json"),
            CreatorsApiJsonContext.Default.GetItemsResponseContent);

        Assert.NotNull(response);
        var item = Assert.Single(response.ItemsResult!.Items!);
        Assert.Equal("B000000001", item.Asin);
        Assert.Equal("B000000000", item.ParentAsin);
        Assert.Null(item.Images!.Primary!.HiRes);

        var listing = item.OffersV2!.Listings![0];
        Assert.Equal(2980d, listing.Price!.Money!.Amount);
        Assert.Equal(3980d, listing.Price.SavingBasis!.Money!.Amount);
        Assert.Equal(SavingBasisType.ListPrice, listing.Price.SavingBasis.SavingBasisType);
        Assert.Equal(25d, listing.Price.Savings!.Percentage);
        Assert.Equal(DealAccessType.PrimeExclusive, listing.DealDetails!.AccessType);
        Assert.Equal(OfferType.LightningDeal, listing.Type);
        Assert.Equal(OfferAvailabilityType.InStock, listing.Availability!.Type);
        Assert.Equal(30, listing.LoyaltyPoints!.Points);

        var error = Assert.Single(response.Errors!);
        Assert.Equal("ItemNotAccessible", error.Code);
    }

    [Fact]
    public void UnknownEnumValuesAndFieldsDoNotBreakDecoding()
    {
        var response = JsonSerializer.Deserialize(
            Fixtures.Read("responses/get-items.json"),
            CreatorsApiJsonContext.Default.GetItemsResponseContent);

        var listing = response!.ItemsResult!.Items![0].OffersV2!.Listings![1];
        var availability = listing.Availability!.Type!.Value;
        Assert.Equal("BACKORDERED", availability.Value);
        Assert.DoesNotContain(availability, OfferAvailabilityType.KnownValues);
    }

    [Fact]
    public void RecursiveBrowseNodeAncestorsDecode()
    {
        var response = JsonSerializer.Deserialize(
            Fixtures.Read("responses/get-items.json"),
            CreatorsApiJsonContext.Default.GetItemsResponseContent);

        var node = response!.ItemsResult!.Items![0].BrowseNodeInfo!.BrowseNodes![0];
        Assert.Equal(42, node.SalesRank);
        Assert.Equal("ルート", node.Ancestor!.Ancestor!.DisplayName);
    }

    [Fact]
    public void GetItemsRequestSerializesToExpectedJson()
    {
        var request = new GetItemsRequestContent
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

        var json = JsonSerializer.Serialize(request, CreatorsApiJsonContext.Default.GetItemsRequestContent);

        var expected = JsonNode.Parse(Fixtures.Read("requests/get-items.json"));
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(json)), json);
    }

    [Fact]
    public void ThrottleErrorCarriesRetryAfter()
    {
        var error = JsonSerializer.Deserialize(
            Fixtures.Read("errors/throttle.json"),
            CreatorsApiJsonContext.Default.ThrottleExceptionResponseContent);

        Assert.Equal("Rate exceeded", error!.Message);
        Assert.Equal(3, error.RetryAfterSeconds);
    }

    [Fact]
    public void OpenEnumComparesByValue()
    {
        Assert.Equal(Condition.New, new Condition("New"));
        Assert.Equal("Price:HighToLow", SortBy.PriceHighToLow.ToString());
        Assert.Contains(SortBy.Relevance, SortBy.KnownValues);
    }
}
