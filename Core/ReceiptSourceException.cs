namespace Core;

public enum SourceFailure
{
    MissingToken,
    Unauthorized,
    Forbidden,
    RateLimited,
    Timeout,
    Unavailable,
    InvalidResponse
}

public class ReceiptSourceException(SourceFailure reason) : Exception(reason.ToString())
{
    public SourceFailure Reason { get; } = reason;
}
