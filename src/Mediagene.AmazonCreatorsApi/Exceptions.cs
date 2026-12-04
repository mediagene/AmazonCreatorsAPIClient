namespace Mediagene.AmazonCreatorsApi;

/// <summary>Creators API の SDK が投げる例外の基底。仕様にない状態コードもこの型で投げる。</summary>
public class CreatorsApiException : Exception
{
    /// <summary>既定のメッセージで作る。</summary>
    public CreatorsApiException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public CreatorsApiException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public CreatorsApiException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>HTTP の状態コード。通信自体が失敗したときは null。</summary>
    public int? StatusCode { get; init; }

    /// <summary>応答の本文。</summary>
    public string? ResponseBody { get; init; }
}

/// <summary>400。要求の形が不正。</summary>
public sealed class ValidationException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public ValidationException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public ValidationException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public ValidationException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public ValidationExceptionResponseContent? Error { get; init; }
}

/// <summary>401。トークンを 1 回取り直して再送しても通らなかった。</summary>
public sealed class UnauthorizedException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public UnauthorizedException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public UnauthorizedException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public UnauthorizedException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public UnauthorizedExceptionResponseContent? Error { get; init; }
}

/// <summary>403。<c>AssociateNotEligible</c>（直近 30 日の売上条件）など。</summary>
public sealed class AccessDeniedException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public AccessDeniedException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public AccessDeniedException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public AccessDeniedException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public AccessDeniedExceptionResponseContent? Error { get; init; }
}

/// <summary>404。</summary>
public sealed class ResourceNotFoundException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public ResourceNotFoundException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public ResourceNotFoundException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public ResourceNotFoundException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public ResourceNotFoundExceptionResponseContent? Error { get; init; }
}

/// <summary>429。再試行しても通らなかったか、待ち時間が <see cref="CreatorsApiOptions.MaxRetryDelay"/> を超えた。</summary>
public sealed class ThrottleException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public ThrottleException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public ThrottleException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public ThrottleException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public ThrottleExceptionResponseContent? Error { get; init; }

    /// <summary>再試行までの推奨待ち時間。</summary>
    public TimeSpan? RetryAfter { get; init; }
}

/// <summary>500。再試行しても通らなかった。</summary>
public sealed class InternalServerException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public InternalServerException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public InternalServerException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public InternalServerException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>応答本文のエラー情報。本文を読めなかったときは null。</summary>
    public InternalServerExceptionResponseContent? Error { get; init; }
}

/// <summary>トークン発行元から取得できなかった。混雑時は 429 と <c>Retry-After: 300</c> が返るが、自動では再試行しない。</summary>
public sealed class TokenAcquisitionException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public TokenAcquisitionException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public TokenAcquisitionException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public TokenAcquisitionException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>再試行までの推奨待ち時間。</summary>
    public TimeSpan? RetryAfter { get; init; }
}

/// <summary>対応していない資格情報のバージョン。</summary>
public sealed class UnsupportedCredentialVersionException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public UnsupportedCredentialVersionException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public UnsupportedCredentialVersionException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public UnsupportedCredentialVersionException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>指定されたバージョン。</summary>
    public string? Version { get; init; }
}

/// <summary>通信の失敗。</summary>
public sealed class CreatorsApiTransportException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public CreatorsApiTransportException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public CreatorsApiTransportException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public CreatorsApiTransportException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>応答の本文を読めなかった。</summary>
public sealed class CreatorsApiDecodingException : CreatorsApiException
{
    /// <summary>既定のメッセージで作る。</summary>
    public CreatorsApiDecodingException() { }

    /// <summary>メッセージを指定して作る。</summary>
    public CreatorsApiDecodingException(string message) : base(message) { }

    /// <summary>メッセージと原因を指定して作る。</summary>
    public CreatorsApiDecodingException(string message, Exception innerException) : base(message, innerException) { }
}
