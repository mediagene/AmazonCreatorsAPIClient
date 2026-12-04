using System.Reflection;
using Xunit;

namespace Mediagene.AmazonCreatorsApi.Tests;

public sealed class PackageVersionTests
{
    /// <summary>User-Agent に載せる版と、csproj の &lt;Version&gt;（パッケージの版）がずれていないこと。</summary>
    [Fact]
    public void SdkVersionMatchesPackageVersion()
    {
        var informational = typeof(CreatorsApiClient).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        Assert.Equal(CreatorsApiInfo.SdkVersion, informational.Split('+')[0]);
    }
}
