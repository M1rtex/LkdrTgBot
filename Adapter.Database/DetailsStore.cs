using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class DetailsStore(ReceiptDbContext db) : IDetailsStore
{
    public async Task<IReadOnlyList<PendingDetails>> GetPendingDetailsAsync(long userId, int take, CancellationToken ct) =>
        await db.Receipts.AsNoTracking().Where(x => x.UserId == userId && !x.HasDetails)
            .OrderByDescending(x => x.PurchasedAt).Take(take)
            .Select(x => new PendingDetails(x.UserId, x.LkdrKey, x.PurchasedAt, false)).ToArrayAsync(ct);

    public Task SaveDetailsAsync(long userId, string key, ReceiptDetails details, CancellationToken ct) =>
        new ReceiptRepository(db).SaveDetailsAsync(userId, key, details, ct);

    public async Task MarkDetailsFailedAsync(long userId, string key, string reason, CancellationToken ct)
    {
        var row = await db.Receipts.SingleOrDefaultAsync(x => x.UserId == userId && x.LkdrKey == key, ct);
        if (row is null) return;
        row.DetailsStatus = "Failed";
        row.DetailsError = reason;
        await db.SaveChangesAsync(ct);
    }
}