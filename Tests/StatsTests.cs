using Application.Models;
using Application.Services;

namespace Tests;

public class StatsTests
{
    [Fact]
    public void PurchasesAreAddedAndReturnsAreSubtracted()
    {
        var date = new DateTime(2026, 10, 1);
        var report = StatsService.Calculate([
            new StatsReceipt(date, new Money(1000), ReceiptOperation.Sale, true, false),
            new StatsReceipt(date, new Money(500), ReceiptOperation.Sale, true, false),
            new StatsReceipt(date, new Money(200), ReceiptOperation.Return, true, false)
        ]);

        Assert.Equal(1500m, report.Sales.Rubles);
        Assert.Equal(200m, report.Returns.Rubles);
        Assert.Equal(1300m, report.Net.Rubles);
    }

    [Fact]
    public void EmptyHistoryHasZeroExpenses()
    {
        var report = StatsService.Calculate([]);

        Assert.Equal(0, report.ReceiptCount);
        Assert.Equal(0m, report.Net.Rubles);
    }

    [Fact]
    public void PendingDetailsAndAdvanceSettlementsAreCountedSeparately()
    {
        var date = new DateTime(2026, 10, 1);
        var report = StatsService.Calculate([
            new StatsReceipt(date, new Money(250), ReceiptOperation.Sale, false, false),
            new StatsReceipt(date, new Money(500), ReceiptOperation.Sale, true, true)
        ]);

        Assert.Equal(1, report.PendingDetailsCount);
        Assert.Equal(1, report.AdvanceSettlementsCount);
        Assert.Equal(0m, report.Net.Rubles);
    }
}
