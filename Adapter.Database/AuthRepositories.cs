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

public sealed class SessionStore(ReceiptDbContext db) : ISessionStore
{
    public async Task<LkdrSession?> GetAsync(long telegramChatId, CancellationToken ct)
    {
        var row = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(x => x.TelegramChatId == telegramChatId, ct);
        if (row is null) return null;
        return new LkdrSession(row.DeviceId, row.RefreshToken, row.AccessToken, row.AccessExpiresAt);
    }

    public async Task SaveAsync(long telegramChatId, LkdrSession session, CancellationToken ct)
    {
        var row = await db.Sessions.SingleOrDefaultAsync(x => x.TelegramChatId == telegramChatId, ct);
        if (row is null) 
            db.Sessions.Add(new SessionRow
            {
                TelegramChatId = telegramChatId, 
                DeviceId = session.DeviceId, 
                RefreshToken = session.RefreshToken, 
                AccessToken = session.AccessToken, 
                AccessExpiresAt = session.AccessExpiresAt
            });
        else { 
            row.DeviceId = session.DeviceId; row.RefreshToken = session.RefreshToken;
            row.AccessToken = session.AccessToken; row.AccessExpiresAt = session.AccessExpiresAt; 
        }
        await db.SaveChangesAsync(ct); db.ChangeTracker.Clear();
    }

    public async Task DeleteAsync(long telegramChatId, CancellationToken ct) =>
        await db.Sessions.Where(x => x.TelegramChatId == telegramChatId).ExecuteDeleteAsync(ct);
}

public sealed class SyncStateRepository(ReceiptDbContext db) : ISyncStateStore
{
    public async Task<SyncState> GetAsync(long id, CancellationToken ct) =>
        await db.SyncStates.AsNoTracking().Where(x => x.UserId == id).Select(x => new SyncState(x.LastSuccessAt, x.BackfillCompleted)).SingleOrDefaultAsync(ct)
        ?? new SyncState(null, false);
    public async Task SaveSuccessAsync(long id, DateTimeOffset at, CancellationToken ct) { await Upsert(id, at, null, ct); }
    public async Task MarkBackfillCompletedAsync(long id, CancellationToken ct) { await Upsert(id, null, true, ct); }
    private async Task Upsert(long id, DateTimeOffset? at, bool? backfill, CancellationToken ct) { var row = await db.SyncStates.SingleOrDefaultAsync(x => x.UserId == id, ct) ?? new SyncStateRow { UserId = id }; if (at is not null) row.LastSuccessAt = at; if (backfill is not null) row.BackfillCompleted = backfill.Value; if (row.UserId == id && db.Entry(row).State == EntityState.Detached) db.SyncStates.Add(row); await db.SaveChangesAsync(ct); }
}
