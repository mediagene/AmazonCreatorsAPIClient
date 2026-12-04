using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

public sealed class ScaffoldTests
{
    [Fact]
    public void DefaultBaseAddressIsCreatorsApiHost()
    {
        Assert.Equal("creatorsapi.amazon", CreatorsApiInfo.DefaultBaseAddress.Host);
    }
}
