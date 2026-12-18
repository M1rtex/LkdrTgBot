using Application.Models;
using Application.Services;

namespace Application.Interfaces;

public interface IDetailsStore
{
    Task<IReadOnlyList<PendingDetails>> GetPendingDetailsAsync(long userId, int take, CancellationToken ct);
    Task SaveDetailsAsync(long userId, string key, ReceiptDetails details, CancellationToken ct);
    Task MarkDetailsFailedAsync(long userId, string key, string reason, CancellationToken ct);
}