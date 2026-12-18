using Application.Models;

namespace Application.Interfaces;

public interface IAccountRepository
{
    Task<Account?> GetAsync(long telegramChatId, CancellationToken ct);
    Task<Account> GetOrCreateAsync(long telegramChatId, CancellationToken ct);
    Task SetStatusAsync(long telegramChatId, AccountStatus status, CancellationToken ct);
    Task SetLastSyncedAtAsync(long telegramChatId, DateTimeOffset at, CancellationToken ct);
}