using Application.Models;

namespace Application.Interfaces;

public interface IReceiptRepository
{
    Task<bool?> HasDetailsAsync(long userId, string key, CancellationToken ct);
    async Task<bool?> HasDetailsAsync(long userId, ReceiptSummary receipt, CancellationToken ct) =>
        await HasDetailsAsync(userId, receipt.Key, ct);
    Task<int> CountAsync(long userId, CancellationToken ct);
    Task AddSummaryAsync(long userId, ReceiptSummary receipt, CancellationToken ct);
    Task SaveDetailsAsync(long userId, string key, ReceiptDetails details, CancellationToken ct);
    Task<IReadOnlyList<SavedReceipt>> ListAsync(
        long userId, ReceiptFilter filter, int offset, int limit, CancellationToken ct);
    Task<ReceiptCard?> FindAsync(long userId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<ProductChoice>> SearchProductsAsync(long userId, string query, CancellationToken ct);
    Task<PriceRecord?> FindProductAsync(long userId, Guid itemId, CancellationToken ct);
    Task<IReadOnlyList<PriceRecord>> ReadPricesAsync(
        long userId, IReadOnlyCollection<string> productKeys, DateTime? from, DateTime? until, CancellationToken ct);
}
