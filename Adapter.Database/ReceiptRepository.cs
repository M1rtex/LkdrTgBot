using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Adapter.Database.Extensions;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class ReceiptRepository(ReceiptDbContext db) : IReceiptRepository
{
    public Task<bool?> HasDetailsAsync(long userId, string key, CancellationToken ct) =>
        db.Receipts.Where(row => row.UserId == userId && row.LkdrKey == key)
            .Select(row => (bool?)row.HasDetails).SingleOrDefaultAsync(ct);

    public Task<bool?> HasDetailsAsync(long userId, ReceiptSummary receipt, CancellationToken ct) =>
        receipt.FiscalId is { } fiscal
            ? db.Receipts.Where(row => row.UserId == userId && row.FiscalDriveNumber == fiscal.FiscalDriveNumber &&
                    row.FiscalDocumentNumber == fiscal.FiscalDocumentNumber)
                .Select(row => (bool?)row.HasDetails).SingleOrDefaultAsync(ct)
            : HasDetailsAsync(userId, receipt.Key, ct);

    public Task<int> CountAsync(long userId, CancellationToken ct) =>
        db.Receipts.CountAsync(row => row.UserId == userId, ct);

    public async Task AddSummaryAsync(long userId, ReceiptSummary receipt, CancellationToken ct)
    {
        db.Receipts.Add(new ReceiptRow
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LkdrKey = receipt.Key,
            FiscalDriveNumber = receipt.FiscalId?.FiscalDriveNumber,
            FiscalDocumentNumber = receipt.FiscalId?.FiscalDocumentNumber,
            PurchasedAt = receipt.PurchasedAt,
            Merchant = receipt.Merchant,
            MerchantKey = receipt.Merchant.NormalizeProductName(),
            Total = receipt.Total.Rubles
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveDetailsAsync(long userId, string key, ReceiptDetails details, CancellationToken ct)
    {
        var row = await db.Receipts.SingleAsync(receipt => receipt.UserId == userId && receipt.LkdrKey == key, ct);
        if (row.HasDetails)
            return;

        row.PurchasedAt = details.PurchasedAt;
        row.Total = details.Total.Rubles;
        if (!string.IsNullOrWhiteSpace(details.Merchant))
        {
            row.Merchant = details.Merchant;
            row.MerchantKey = details.Merchant.NormalizeProductName();
        }
        row.Operation = details.Operation;
        row.Items.AddRange(details.Items.Select((item, index) => new ItemRow
        {
            Position = index,
            Name = item.Name,
            ProductKey = item.ProductKey,
            Quantity = item.Quantity,
            UnitPrice = item.UnitPrice.Rubles,
            LineTotal = item.LineTotal.Rubles,
            PaymentType = item.PaymentType,
            HasComparablePrice = item.HasComparablePrice
        }));
        row.HasDetails = true;
        row.DetailsStatus = "Loaded";
        row.RawDetails = System.Text.Json.JsonSerializer.Serialize(details);
        db.Outbox.Add(new OutboxRow
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ReceiptKey = row.LkdrKey,
            Kind = NotificationKind.ReceiptDetailsLoaded,
            Status = OutboxStatus.Pending,
            Attempts = 0,
            AvailableAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SavedReceipt>> ListAsync(
        long userId, ReceiptFilter filter, int offset, int limit, CancellationToken ct)
    {
        var query = db.Receipts.AsNoTracking().Where(row => row.UserId == userId);
        if (filter.From is { } from)
            query = query.Where(row => row.PurchasedAt >= from);
        if (filter.Until is { } until)
            query = query.Where(row => row.PurchasedAt < until);
        if (!string.IsNullOrWhiteSpace(filter.Merchant))
        {
            var merchant = filter.Merchant.NormalizeProductName();
            query = query.Where(row => row.MerchantKey.Contains(merchant));
        }

        var ordered = query.OrderByDescending(row => row.PurchasedAt).ThenBy(row => row.Id);
        if (filter.Sort == ReceiptSort.Newest)
            return await SelectSummaries(ordered.Skip(offset).Take(limit)).ToArrayAsync(ct);
        
        var summaries = await SelectSummaries(ordered).ToArrayAsync(ct);
        return summaries.OrderByDescending(receipt => receipt.Total.Rubles).Skip(offset).Take(limit).ToArray();
    }

    public async Task<ReceiptCard?> FindAsync(long userId, Guid id, CancellationToken ct)
    {
        var row = await db.Receipts.AsNoTracking().Include(receipt => receipt.Items)
            .SingleOrDefaultAsync(receipt => receipt.UserId == userId && receipt.Id == id, ct);
        return row is null ? null : new ReceiptCard(
            new SavedReceipt(row.Id, row.PurchasedAt, row.Merchant, new Money(row.Total), row.HasDetails),
            row.Items.OrderBy(item => item.Position).Select(item => new ReceiptItem(
                item.Name, item.Quantity, new Money(item.UnitPrice), new Money(item.LineTotal), item.PaymentType)).ToArray());
    }

    public async Task<IReadOnlyList<ProductChoice>> SearchProductsAsync(long userId, string query, CancellationToken ct)
    {
        var search = query.NormalizeProductName();
        var products = await PriceItems(userId).Where(item => item.ProductKey.Contains(search))
            .OrderBy(item => item.ProductKey).ThenByDescending(item => item.Receipt.PurchasedAt).ThenBy(item => item.Id)
            .Select(item => new { item.Id, item.Name, item.ProductKey }).ToArrayAsync(ct);

        return products.DistinctBy(item => item.ProductKey).Take(12)
            .Select(item => new ProductChoice(item.Id, item.Name)).ToArray();
    }

    public Task<PriceRecord?> FindProductAsync(long userId, Guid itemId, CancellationToken ct) =>
        ReadObservationAsync(PriceItems(userId).Where(item => item.Id == itemId), ct);

    public async Task<IReadOnlyList<PriceRecord>> ReadPricesAsync(
        long userId, IReadOnlyCollection<string> productKeys, DateTime? from, DateTime? until, CancellationToken ct)
    {
        if (productKeys.Count == 0)
            return [];

        var query = PriceItems(userId).Where(item => productKeys.Contains(item.ProductKey));
        if (from is { } first)
            query = query.Where(item => item.Receipt.PurchasedAt >= first);
        if (until is { } last)
            query = query.Where(item => item.Receipt.PurchasedAt < last);

        var rows = await SelectObservations(query.OrderByDescending(item => item.Receipt.PurchasedAt)
            .ThenBy(item => item.Id)).ToArrayAsync(ct);
        return rows.Select(row => row.ToObservation()).ToArray();
    }

    private IQueryable<ItemRow> PriceItems(long userId) =>
        db.Items.AsNoTracking().Where(item => item.Receipt.UserId == userId &&
            item.Receipt.Operation == ReceiptOperation.Sale && item.HasComparablePrice);

    private static IQueryable<SavedReceipt> SelectSummaries(IQueryable<ReceiptRow> rows) =>
        rows.Select(row => new SavedReceipt(row.Id, row.PurchasedAt, row.Merchant, new Money(row.Total), row.HasDetails));

    private static async Task<PriceRecord?> ReadObservationAsync(IQueryable<ItemRow> rows, CancellationToken ct)
    {
        var row = await SelectObservations(rows).SingleOrDefaultAsync(ct);
        return row?.ToObservation();
    }

    private static IQueryable<ObservationRow> SelectObservations(IQueryable<ItemRow> rows) =>
        rows.Select(item => new ObservationRow(item.Id, item.ProductKey, item.Name, item.Receipt.PurchasedAt,
            item.Receipt.Merchant, item.Quantity, item.LineTotal));

    private sealed record ObservationRow(
        Guid Id, string ProductKey, string Name, DateTime Date, string Merchant, decimal Quantity, decimal Total)
    {
        public PriceRecord ToObservation() =>
            new(Id, ProductKey, Name, Date, Merchant, Quantity, new Money(Total / Quantity));
    }
}
