using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Models;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class StatsReceiptReader(ReceiptDbContext db) : IStatsReceiptReader
{
    public async Task<IReadOnlyList<StatsReceipt>> ReadAsync(
        long userId, DateTime from, DateTime until, CancellationToken ct)
    {
        var rows = await db.Receipts.AsNoTracking()
            .Where(row => row.UserId == userId && row.PurchasedAt >= from && row.PurchasedAt < until)
            .Select(row => new StatsReceipt(row.PurchasedAt, new Money(row.Total), row.Operation,
                row.HasDetails, false))
            .ToArrayAsync(ct);
        return rows;
    }
}