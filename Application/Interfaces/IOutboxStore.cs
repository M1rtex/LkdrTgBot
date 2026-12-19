using Application.Models;

namespace Application.Interfaces;

public interface IOutboxStore
{
    Task<IReadOnlyList<OutboxMessage>> ClaimAsync(int take, DateTimeOffset now, CancellationToken ct);
    Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct);
    Task MarkFailedAsync(Guid id, DateTimeOffset nextAttempt, string error, CancellationToken ct);
}