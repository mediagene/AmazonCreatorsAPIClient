using System.Text.Json.Serialization;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>トークン発行元の応答。</summary>
internal sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string? AccessToken,
    [property: JsonPropertyName("expires_in")] double? ExpiresIn);

[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(AccessToken))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class TokenJsonContext : JsonSerializerContext;
