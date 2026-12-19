using Application.Models;

namespace Application.Interfaces;

public interface ISessionStore
{
    Task<LkdrSession?> GetAsync(long telegramChatId, CancellationToken ct);
    Task SaveAsync(long telegramChatId, LkdrSession session, CancellationToken ct);
    Task DeleteAsync(long telegramChatId, CancellationToken ct);
}