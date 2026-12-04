using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mediagene.AmazonCreatorsApi;

/// <summary>
/// 未知の値を受け取っても失敗しない「開いた列挙」。
/// </summary>
/// <remarks>
/// Amazon が列挙に値を足しても、既存のクライアントがデコードに失敗しないようにするため、
/// C# の <c>enum</c> ではなく文字列を包んだ値型で表す。既知の値は静的プロパティとして持つ。
/// </remarks>
/// <typeparam name="TSelf">実装する型自身。</typeparam>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "「開いた列挙 (open enum)」は仕様の x-open-enum と Swift 側 OpenEnum に揃えた用語であり、意図した命名。")]
public interface IOpenEnum<TSelf>
    where TSelf : struct, IOpenEnum<TSelf>
{
    /// <summary>API 上の文字列表現。</summary>
    string Value { get; }

    /// <summary>文字列から値を作る。未知の値も受け付ける。</summary>
    /// <param name="value">API 上の文字列表現。</param>
    /// <returns>値。</returns>
    static abstract TSelf FromValue(string value);
}

/// <summary>
/// <see cref="IOpenEnum{TSelf}"/> を JSON の文字列として読み書きする変換器。
/// </summary>
/// <typeparam name="T">開いた列挙の型。</typeparam>
public sealed class OpenEnumJsonConverter<T> : JsonConverter<T>
    where T : struct, IOpenEnum<T>
{
    /// <inheritdoc/>
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"{typeof(T).Name} には文字列が必要ですが、{reader.TokenType} でした。");
        }

        return T.FromValue(reader.GetString()!);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
