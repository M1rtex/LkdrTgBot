using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class SyncStateStore(ReceiptDbContext db) : ISyncStateStore
{
    public async Task<SyncState> GetAsync(long telegramChatId, CancellationToken ct)
    {
        var row = await db.SyncStates.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == telegramChatId, ct);
        return row is null ? new SyncState(null, false) : new SyncState(row.LastSuccessAt, row.BackfillCompleted);
    }

    public async Task SaveSuccessAsync(long telegramChatId, DateTimeOffset at, CancellationToken ct)
    {
        var row = await db.SyncStates.SingleOrDefaultAsync(x => x.UserId == telegramChatId, ct);
        if (row is null) db.SyncStates.Add(new SyncStateRow { UserId = telegramChatId, LastSuccessAt = at });
        else row.LastSuccessAt = at;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkBackfillCompletedAsync(long telegramChatId, CancellationToken ct)
    {
        var row = await db.SyncStates.SingleOrDefaultAsync(x => x.UserId == telegramChatId, ct);
        if (row is null) db.SyncStates.Add(new SyncStateRow { UserId = telegramChatId, BackfillCompleted = true });
        else row.BackfillCompleted = true;
        await db.SaveChangesAsync(ct);
    }
}
