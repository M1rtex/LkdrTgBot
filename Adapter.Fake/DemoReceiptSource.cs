using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;

namespace Adapter.Fake;

internal sealed class DemoReceiptSource : IReceiptSource
{
    private static readonly ReceiptDetails[] Details = Enumerable.Range(0, 12).Select(index =>
    {
        var october = index >= 6;
        var coffee = october ? 500m : 540m;
        var milk = october ? 90m : 95m;
        var merchant = index % 2 == 0 ? "Учебный магазин «Север»" : "Учебный магазин «Юг»";
        return new ReceiptDetails(
            new DateTime(2026, october ? 10 : 11, 25 - index % 6 * 3, 10, 0, 0),
            merchant, new Money(coffee + milk), ReceiptOperation.Sale,
            [
                new ReceiptItem("Кофе 250 г", 1, new Money(coffee), new Money(coffee), 4),
                new ReceiptItem("Молоко 1 л", 1, new Money(milk), new Money(milk), 4)
            ]);
    }).ToArray();

    private static readonly ReceiptSummary[] Summaries = Details.Select((receipt, index) =>
        new ReceiptSummary($"demo-{index}", receipt.PurchasedAt, receipt.Merchant, receipt.Total)).ToArray();

    public Task<ReceiptPage> ReadPageAsync(long userId, int offset, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var receipts = Summaries.Skip(offset).Take(10).ToArray();
        return Task.FromResult(new ReceiptPage(receipts, offset + receipts.Length < Summaries.Length));
    }

    public Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var index = Array.FindIndex(Summaries, receipt => receipt.Key == key);
        if (index < 0)
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        return Task.FromResult(Details[index]);
    }
}