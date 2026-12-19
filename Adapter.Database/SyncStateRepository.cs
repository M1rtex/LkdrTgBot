using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class SyncStateRepository(ReceiptDbContext db) : ISyncStateStore
{
    public async Task<SyncState> GetAsync(long id, CancellationToken ct) =>
        await db.SyncStates.AsNoTracking().Where(x => x.UserId == id).Select(x => new SyncState(x.LastSuccessAt, x.BackfillCompleted)).SingleOrDefaultAsync(ct)
        ?? new SyncState(null, false);
    public async Task SaveSuccessAsync(long id, DateTimeOffset at, CancellationToken ct) { await Upsert(id, at, null, ct); }
    public async Task MarkBackfillCompletedAsync(long id, CancellationToken ct) { await Upsert(id, null, true, ct); }
    private async Task Upsert(long id, DateTimeOffset? at, bool? backfill, CancellationToken ct) { var row = await db.SyncStates.SingleOrDefaultAsync(x => x.UserId == id, ct) ?? new SyncStateRow { UserId = id }; if (at is not null) row.LastSuccessAt = at; if (backfill is not null) row.BackfillCompleted = backfill.Value; if (row.UserId == id && db.Entry(row).State == EntityState.Detached) db.SyncStates.Add(row); await db.SaveChangesAsync(ct); }
}