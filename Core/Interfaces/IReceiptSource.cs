using Core.Models;

namespace Core.Interfaces;

public interface IReceiptSource
{
    Task<IReadOnlyList<ReceiptSummary>> ReadRecentAsync(long userId, CancellationToken ct);
    Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct);
}
