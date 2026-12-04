using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

/// <summary>
/// 実 API（www.amazon.co.jp、2026-12-04）の応答を tools/capture/sanitize.py で縮めたフィクスチャを読む。
/// Swift 版の CapturedFixtureTests と同じ表。
/// </summary>
public sealed class CapturedFixtureTests
{
    private static T Decode<T>(string path, JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.Deserialize(Fixtures.Read(path), typeInfo)!;

    [Fact]
    public void GetItemsDecodesDealPriceAndBrowseNodes()
    {
        var item = Assert.Single(Decode("responses/captured/get-items.json", CreatorsApiJsonContext.Default.GetItemsResponseContent).ItemsResult!.Items!);

        Assert.Equal("B000000001", item.Asin);
        Assert.Equal("B000000002", item.ParentAsin);
        Assert.Equal("Title 1", item.ItemInfo!.Title!.DisplayValue);
        Assert.Equal("M", item.ItemInfo.ProductInfo!.Size!.DisplayValue);

        var listing = Assert.Single(item.OffersV2!.Listings!);
        Assert.Equal(OfferAvailabilityType.InStock, listing.Availability!.Type);
        Assert.Equal(OfferConditionValue.New, listing.Condition!.Value);
        Assert.True(listing.IsBuyBoxWinner);
        Assert.False(listing.ViolatesMap);
        Assert.Equal(DealAccessType.All, listing.DealDetails!.AccessType);
        Assert.Equal("日替わり目玉商品", listing.DealDetails.Badge);
        Assert.Equal("2026-12-07T14:59:59Z", listing.DealDetails.EndTime);
        Assert.Equal(12870d, listing.Price!.Money!.Amount);
        Assert.Equal("JPY", listing.Price.Money.Currency);
        Assert.Equal(19800d, listing.Price.SavingBasis!.Money!.Amount);
        Assert.Equal(SavingBasisType.ListPrice, listing.Price.SavingBasis.SavingBasisType);
        Assert.Equal(35d, listing.Price.Savings!.Percentage);
        Assert.Equal(0, listing.LoyaltyPoints!.Points);

        // 日本のマーケットプレイスでは highRes を頼んでも返らない。
        Assert.Null(item.Images!.Primary!.HiRes);
        Assert.Equal(500, item.Images.Primary.Large!.Height);

        var node = item.BrowseNodeInfo!.BrowseNodes![0];
        Assert.Equal(16, node.SalesRank);
        Assert.Equal("ファッション", node.Ancestor!.Ancestor!.Ancestor!.Ancestor!.DisplayName);
        Assert.Null(node.Ancestor.Ancestor.Ancestor.Ancestor.Ancestor);
        Assert.Equal(1869, item.BrowseNodeInfo.WebsiteSalesRank!.SalesRank);
    }

    [Fact]
    public void SearchItemsDecodesDimensionsExternalIdsAndRefinements()
    {
        var result = Decode("responses/captured/search-items.json", CreatorsApiJsonContext.Default.SearchItemsResponseContent).SearchResult!;

        Assert.Equal(462, result.TotalResultCount);
        Assert.Equal(2, result.Items!.Count);
        var info = result.Items[0].ItemInfo!;
        Assert.Equal(1.153541, info.ProductInfo!.ItemDimensions!.Height!.DisplayValue);
        Assert.Equal("インチ", info.ProductInfo.ItemDimensions.Height.Unit);
        Assert.Equal(1, info.ProductInfo.UnitCount!.DisplayValue);
        Assert.Equal("0000000000001", Assert.Single(info.ExternalIds!.Eans!.DisplayValues!));
        Assert.Equal("Warranty 1", info.ManufactureInfo!.Warranty!.DisplayValue);
        Assert.Equal(45, result.Items[0].OffersV2!.Listings![0].LoyaltyPoints!.Points);

        var searchIndex = result.SearchRefinements!.SearchIndex!;
        Assert.Equal("SearchIndex", searchIndex.Id);
        Assert.Equal(3, searchIndex.Bins!.Count);
        Assert.Contains("tag=example-22", result.SearchUrl!, StringComparison.Ordinal);
    }

    [Fact]
    public void GetVariationsDecodesSummaryWithoutPriceRange()
    {
        var result = Decode("responses/captured/get-variations.json", CreatorsApiJsonContext.Default.GetVariationsResponseContent).VariationsResult!;

        var summary = result.VariationSummary!;
        Assert.Equal(1, summary.PageCount);
        Assert.Equal(3, summary.VariationCount);
        // 価格帯を頼んでも、全バリエーションが同じ価格だと返らない。
        Assert.Null(summary.Price);
        Assert.Equal("size_name", summary.VariationDimensions![0].Name);
        Assert.Equal(2, summary.VariationDimensions[0].Values!.Count);

        var attributes = result.Items![0].VariationAttributes!;
        Assert.Equal("size_name", attributes[0].Name);
        Assert.Equal("S", attributes[0].Value);
    }

    [Fact]
    public void GetBrowseNodesDecodesLeafNodeAndPartialError()
    {
        var response = Decode("responses/captured/get-browse-nodes.json", CreatorsApiJsonContext.Default.GetBrowseNodesResponseContent);

        var node = Assert.Single(response.BrowseNodesResult!.BrowseNodes!);
        Assert.Equal("10210363051", node.Id);
        Assert.Equal("ダウンジャケット", node.DisplayName);
        Assert.False(node.IsRoot);
        // 末端のノードは children を頼んでも返らず、salesRank も付かない。
        Assert.Null(node.Children);
        Assert.Null(node.SalesRank);
        Assert.Equal("ファッション", node.Ancestor!.Ancestor!.Ancestor!.Ancestor!.Ancestor!.Ancestor!.DisplayName);
        Assert.Null(node.Ancestor.Ancestor.Ancestor.Ancestor.Ancestor.Ancestor.Ancestor);

        // 存在しない ID は要求全体を失敗させず、200 の errors に入る。
        var error = Assert.Single(response.Errors!);
        Assert.Equal("InvalidParameterValue", error.Code);
        Assert.Contains("9223372036854775807", error.Message!, StringComparison.Ordinal);
    }

    [Fact]
    public void BrowseNodeIdValidationErrorHasNoFieldList()
    {
        var error = Decode("errors/validation-browse-node-ids.json", CreatorsApiJsonContext.Default.ValidationExceptionResponseContent);

        Assert.Equal(ValidationExceptionReason.FieldValidationFailed, error.Reason);
        Assert.Null(error.FieldList);
        Assert.Contains("browseNodeIds", error.Message!, StringComparison.Ordinal);
    }
}
