using Adapter.Database;
using Application.Models;
using Microsoft.EntityFrameworkCore;
using Tests.Helpers;

namespace Tests;

public class DatabaseTests
{
    private static readonly DateTime Date = new(2026, 10, 15);
    private static readonly ReceiptSummary Receipt = new("a", Date, "Север", new Money(150));
    private static readonly ReceiptFilter All = new(null, null, null, ReceiptSort.Newest);

    [Fact]
    public async Task SaveReceiptWithItems()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        var milk = new ReceiptItem("Молоко", 2, new Money(75), new Money(150), 4);
        var details = new ReceiptDetails(Date, "Север", new Money(150), ReceiptOperation.Sale, [milk]);

        await receipts.AddSummaryAsync(1, Receipt, default);
        await receipts.SaveDetailsAsync(1, "a", details, default);

        var saved = Assert.Single(await receipts.ListAsync(1, All, 0, 10, default));
        Assert.True(saved.HasDetails);
        Assert.Equal(150m, saved.Total.Rubles);
        var card = await receipts.FindAsync(1, saved.Id, default);
        Assert.NotNull(card);
        Assert.Equal(milk, Assert.Single(card.Items));
    }

    [Fact]
    public async Task DuplicateReceiptIsRejected()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        await receipts.AddSummaryAsync(1, Receipt, default);

        await Assert.ThrowsAsync<DbUpdateException>(() => receipts.AddSummaryAsync(1, Receipt, default));
        Assert.Equal(1, await receipts.CountAsync(1, default));
    }

    [Fact]
    public async Task OtherUserCannotOpenReceipt()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        await receipts.AddSummaryAsync(1, Receipt, default);
        var saved = Assert.Single(await receipts.ListAsync(1, All, 0, 10, default));

        Assert.Empty(await receipts.ListAsync(2, All, 0, 10, default));
        Assert.Null(await receipts.FindAsync(2, saved.Id, default));
    }

    [Fact]
    public async Task FilterByMonthAndMerchant()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        await receipts.AddSummaryAsync(1, Receipt, default);
        await receipts.AddSummaryAsync(1, Receipt with { Key = "b", Merchant = "Юг" }, default);
        await receipts.AddSummaryAsync(1, Receipt with { Key = "c", PurchasedAt = new DateTime(2026, 11, 1) }, default);

        var october = new DateTime(2026, 10, 1);
        var filter = new ReceiptFilter(october, october.AddMonths(1), "север", ReceiptSort.Newest);
        var result = Assert.Single(await receipts.ListAsync(1, filter, 0, 10, default));

        Assert.Equal(Date, result.PurchasedAt);
        Assert.Equal("Север", result.Merchant);
    }

    [Fact]
    public async Task HighestTotalComesFirst()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        await receipts.AddSummaryAsync(1, Receipt, default);
        var expensive = new ReceiptSummary("b", Date.AddDays(-1), "Юг", new Money(500));
        await receipts.AddSummaryAsync(1, expensive, default);

        var filter = All with { Sort = ReceiptSort.HighestTotal };
        var result = await receipts.ListAsync(1, filter, 0, 10, default);

        Assert.Equal(new decimal[] { 500, 150 }, result.Select(row => row.Total.Rubles));
    }
}
