using System.Text.Json.Serialization.Metadata;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// Creators API の 1 つの操作の記述。生成コードの <see cref="CreatorsOperations"/> が持つ。
/// </summary>
/// <typeparam name="TRequest">要求本文の型。</typeparam>
/// <typeparam name="TResponse">成功時の応答本文の型。</typeparam>
/// <param name="Name">操作名。</param>
/// <param name="Method">HTTP メソッド。</param>
/// <param name="Path">ベース URL からのパス。</param>
/// <param name="RequestTypeInfo">要求本文のシリアライズ情報。</param>
/// <param name="ResponseTypeInfo">応答本文のシリアライズ情報。</param>
public sealed record CreatorsOperation<TRequest, TResponse>(
    string Name,
    string Method,
    string Path,
    JsonTypeInfo<TRequest> RequestTypeInfo,
    JsonTypeInfo<TResponse> ResponseTypeInfo);
