using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class AccountRepository(ReceiptDbContext db) : IAccountRepository
{
    public async Task<Account> GetAsync(long telegramChatId, CancellationToken ct) =>
        await db.Accounts.AsNoTracking().Where(x => x.TelegramChatId == telegramChatId)
            .Select(x => new Account(new AccountId(x.Id), x.TelegramChatId, x.Status, x.LastSyncedAt)).SingleOrDefaultAsync(ct);

    public async Task<Account> GetOrCreateAsync(long telegramChatId, CancellationToken ct)
    {
        var account = await GetAsync(telegramChatId, ct);
        if (account is not null) return account;
        var row = new AccountRow { Id = Guid.NewGuid(), TelegramChatId = telegramChatId, Status = AccountStatus.Paused };
        db.Accounts.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return (await GetAsync(telegramChatId, ct))!; }
        return new Account(new AccountId(row.Id), row.TelegramChatId, row.Status, row.LastSyncedAt);
    }

    public async Task SetStatusAsync(long telegramChatId, AccountStatus status, CancellationToken ct) =>
        _ = await db.Accounts.Where(x => x.TelegramChatId == telegramChatId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status), ct);

    public async Task SetLastSyncedAtAsync(long telegramChatId, DateTimeOffset at, CancellationToken ct) =>
        _ = await db.Accounts.Where(x => x.TelegramChatId == telegramChatId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastSyncedAt, at), ct);
}
