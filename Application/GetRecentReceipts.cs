using Domain;

namespace Application;

public interface IReceiptSource
{
    Task<IReadOnlyList<ReceiptSummary>> ReadRecentAsync(long userId, CancellationToken ct);
    Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct);
}

public sealed class GetRecentReceipts(IReceiptSource source)
{
    public const int MaxCount = 30;

    public async Task<IReadOnlyList<ReceiptSummary>> ExecuteAsync(long userId, int count, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxCount);

        var receipts = await source.ReadRecentAsync(userId, ct);
        return receipts.Take(count).ToArray();
    }
}

public sealed class GetReceiptDetails(IReceiptSource source)
{
    public Task<ReceiptDetails> ExecuteAsync(long userId, string key, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return source.ReadDetailsAsync(userId, key.Trim(), ct);
    }
}

public sealed class ReceiptSourceException(string message) : Exception(message)
{
}
