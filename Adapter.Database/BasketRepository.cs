using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class BasketRepository(ReceiptDbContext db) : IBasketRepository
{
    public async Task<IReadOnlyList<BasketItem>> ListAsync(long userId, CancellationToken ct) =>
        await db.Basket.AsNoTracking().Where(row => row.UserId == userId).OrderBy(row => row.ProductKey)
            .Select(row => new BasketItem(row.Id, row.ProductKey, row.Name, row.Quantity)).ToArrayAsync(ct);

    public async Task<bool> AddAsync(long userId, PriceRecord product, CancellationToken ct)
    {
        if (await db.Basket.AnyAsync(row => row.UserId == userId && row.ProductKey == product.ProductKey, ct))
            return false;

        db.Basket.Add(new BasketRow
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProductKey = product.ProductKey,
            Name = product.Name,
            Quantity = 1
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> SetQuantityAsync(long userId, Guid id, decimal quantity, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return await db.Basket.Where(row => row.UserId == userId && row.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Quantity, quantity), ct) != 0;
    }

    public async Task<bool> RemoveAsync(long userId, Guid id, CancellationToken ct) =>
        await db.Basket.Where(row => row.UserId == userId && row.Id == id).ExecuteDeleteAsync(ct) != 0;
}