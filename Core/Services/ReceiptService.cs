using Core.Interfaces;
using Core.Models;

namespace Core.Services;

public class ReceiptService(IReceiptSource source)
{
    public const int MaxCount = 30;

    public async Task<IReadOnlyList<ReceiptSummary>> GetRecentAsync(long userId, int count, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxCount);

        var receipts = await source.ReadRecentAsync(userId, ct);
        return receipts.Take(count).ToArray();
    }

    public async Task<ReceiptDetails?> GetByNumberAsync(long userId, int number, CancellationToken ct)
    {
        var receipts = await GetRecentAsync(userId, number, ct);
        if (number > receipts.Count)
            return null;

        var receipt = receipts[number - 1];
        return await GetByKeyAsync(userId, receipt.Key, ct);
    }

    public Task<ReceiptDetails> GetByKeyAsync(long userId, string key, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return source.ReadDetailsAsync(userId, key.Trim(), ct);
    }
}
