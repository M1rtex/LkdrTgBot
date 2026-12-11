using Domain;

namespace Application;

public interface IReceiptSource
{
    Task<IReadOnlyList<ReceiptSummary>> ReadRecentAsync(long userId, CancellationToken ct);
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

public sealed class ReceiptSourceException(string message) : Exception(message)
{
}
