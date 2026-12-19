namespace Application.Models;

public enum SourceFailure
{
    NotConnected,
    SessionExpired,
    Forbidden,
    RateLimited,
    Unavailable,
    InvalidResponse,
    MissingToken,
    Timeout,
    Unauthorized
}

public sealed class ReceiptSourceException(SourceFailure failure) : Exception(failure.ToString())
{
    public SourceFailure Failure { get; } = failure;
}