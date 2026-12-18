using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class OutboxStore(ReceiptDbContext db) : IOutboxStore
{
    public async Task<IReadOnlyList<OutboxMessage>> ClaimAsync(int take, DateTimeOffset now, CancellationToken ct)
    {
        if (take <= 0)
            return [];

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        
        var candidates = await db.Outbox
            .Where(x => x.Status == OutboxStatus.Pending || x.Status == OutboxStatus.Failed)
            .ToListAsync(ct);

        var rows = candidates
            .Where(x => x.AvailableAt <= now)
            .OrderBy(x => x.AvailableAt)
            .ThenBy(x => x.Id)
            .Take(take)
            .ToList();

        if (rows.Count == 0)
        {
            await transaction.CommitAsync(ct);
            return [];
        }

        foreach (var row in rows)
        {
            row.Status = OutboxStatus.Processing;
            row.Attempts++;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return rows.Select(MapToDomain).ToArray();
    }

    public Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct) =>
        db.Outbox
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, OutboxStatus.Delivered)
                .SetProperty(x => x.DeliveredAt, at), ct);

    public Task MarkFailedAsync(Guid id, DateTimeOffset nextAttempt, string error, CancellationToken ct) =>
        db.Outbox
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, OutboxStatus.Failed)
                .SetProperty(x => x.AvailableAt, nextAttempt)
                .SetProperty(x => x.LastError, error), ct);

    private static OutboxMessage MapToDomain(OutboxRow row) => new(
        row.Id,
        row.UserId,
        row.ReceiptKey,
        row.Kind,
        row.Status,
        row.Attempts,
        row.AvailableAt,
        row.DeliveredAt,
        row.LastError);
}