using Application.Models;

namespace Application.Interfaces;

public interface ISyncStateStore
{
    Task<SyncState> GetAsync(long telegramChatId, CancellationToken ct);
    Task SaveSuccessAsync(long telegramChatId, DateTimeOffset at, CancellationToken ct);
    Task MarkBackfillCompletedAsync(long telegramChatId, CancellationToken ct);
}