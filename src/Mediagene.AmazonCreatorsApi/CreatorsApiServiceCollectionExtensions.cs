using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>DI への登録。</summary>
public static class CreatorsApiServiceCollectionExtensions
{
    /// <summary>トークン発行元に使う名前付き HttpClient の名前。</summary>
    public const string TokenHttpClientName = "Mediagene.AmazonCreatorsApi.Token";

    /// <summary>
    /// <see cref="ICreatorsApiClient"/> を型付き HttpClient として登録する。
    /// </summary>
    /// <remarks>
    /// <see cref="ICredentialProvider"/> は呼び出し側で登録すること。<see cref="ITokenStore"/> は未登録ならメモリの実装を使う。
    /// トークンとレート制限の状態はシングルトンで、HttpClient の作り直しをまたいで共有する。
    /// </remarks>
    public static IHttpClientBuilder AddCreatorsApi(this IServiceCollection services, Action<CreatorsApiOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.Configure(configure);
        services.TryAddSingleton<ITokenStore, InMemoryTokenStore>();
        services.AddHttpClient(TokenHttpClientName);
        services.TryAddSingleton(sp => new TokenManager(
            sp.GetRequiredService<ICredentialProvider>(),
            sp.GetRequiredService<ITokenStore>(),
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(TokenHttpClientName),
            SdkClock.System));
        services.TryAddSingleton(sp => new RateLimiter(
            sp.GetRequiredService<IOptions<CreatorsApiOptions>>().Value.RequestsPerSecond,
            SdkClock.System));

        return services
            .AddHttpClient<ICreatorsApiClient, CreatorsApiClient>((sp, client) =>
                client.BaseAddress = sp.GetRequiredService<IOptions<CreatorsApiOptions>>().Value.BaseAddress)
            .AddHttpMessageHandler(sp =>
            {
                var options = sp.GetRequiredService<IOptions<CreatorsApiOptions>>().Value;
                return new RetryHandler(options.MaxRetries, options.MaxRetryDelay, options.BaseRetryDelay, SdkClock.System);
            })
            .AddHttpMessageHandler(sp => new RateLimitHandler(sp.GetRequiredService<RateLimiter>()))
            .AddHttpMessageHandler(sp => new AuthHandler(sp.GetRequiredService<TokenManager>()));
    }
}
