using Adapter.Database;
using Application.Models;
using Application.Services;
using Tests.Helpers;

namespace Tests;

public class BasketTests
{
    private static readonly DateTime October = new(2026, 10, 1);
    private static readonly DateTime November = new(2026, 11, 1);

    [Fact]
    public async Task BasketUsesQuantityAndMedianPrice()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        var basket = new BasketRepository(db);
        var service = new BasketService(basket, receipts);
        await AddMilkAsync(receipts, October, 80);
        await AddMilkAsync(receipts, October.AddDays(1), 100);
        await AddMilkAsync(receipts, October.AddDays(2), 300);
        await AddMilkAsync(receipts, November, 100);
        await AddMilkAsync(receipts, November.AddDays(1), 120);

        var milk = Assert.Single(await receipts.SearchProductsAsync(1, "молоко", default));
        var product = await receipts.FindProductAsync(1, milk.ItemId, default);
        Assert.NotNull(product);
        await basket.AddAsync(1, product, default);
        var item = Assert.Single(await basket.ListAsync(1, default));
        await basket.SetQuantityAsync(1, item.Id, 2, default);

        var comparison = await service.CompareAsync(1, October, November, default);

        Assert.Equal(200m, comparison.BaseTotal.Rubles);
        Assert.Equal(220m, comparison.CurrentTotal.Rubles);
        Assert.Equal(10m, comparison.ChangePercent);
    }

    [Fact]
    public async Task MissingPriceDoesNotBecomeZeroPercent()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        var basket = new BasketRepository(db);
        var service = new BasketService(basket, receipts);
        await AddMilkAsync(receipts, October, 100);
        var milk = Assert.Single(await receipts.SearchProductsAsync(1, "молоко", default));
        var product = await receipts.FindProductAsync(1, milk.ItemId, default);
        Assert.NotNull(product);
        await basket.AddAsync(1, product, default);

        var comparison = await service.CompareAsync(1, October, November, default);

        Assert.Equal(0, comparison.MatchedCount);
        Assert.Null(Assert.Single(comparison.Lines).CurrentUnitPrice);
        Assert.Null(comparison.ChangePercent);
    }

    private static async Task AddMilkAsync(ReceiptRepository receipts, DateTime date, decimal price)
    {
        var key = date.ToString("yyyyMMdd");
        var total = new Money(price);
        var summary = new ReceiptSummary(key, date, "Север", total);
        var milk = new ReceiptItem("Молоко", 1, total, total, 4);
        var details = new ReceiptDetails(date, "Север", total, ReceiptOperation.Sale, [milk]);

        await receipts.AddSummaryAsync(1, summary, default);
        await receipts.SaveDetailsAsync(1, key, details, default);
    }
}
