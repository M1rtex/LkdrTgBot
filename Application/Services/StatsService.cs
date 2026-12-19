using Application.Models;

namespace Application.Services;

public interface IStatsReceiptReader
{
    Task<IReadOnlyList<StatsReceipt>> ReadAsync(long userId, DateTime from, DateTime until, CancellationToken ct);
}

public sealed class StatsService(IStatsReceiptReader receipts)
{
    public async Task<StatsReport> GetAsync(long userId, DateTime from, DateTime until, CancellationToken ct)
    {
        if (until < from)
            throw new ArgumentException("Incorrect stats period direction.", nameof(until));

        var rows = await receipts.ReadAsync(userId, from, until, ct);
        return Calculate(rows);
    }
    
    public static StatsReport Calculate(IEnumerable<StatsReceipt> receipts)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        var receiptCount = 0;
        var pending = 0;
        var salesCount = 0;
        var returnsCount = 0;
        var settlements = 0;
        decimal sales = 0, returns = 0;

        foreach (var receipt in receipts)
        {
            receiptCount++;
            if (!receipt.HasDetails)
                pending++;
            else if (receipt is { Operation: ReceiptOperation.Sale, IsAdvanceSettlement: true })
                settlements++;
            else if (receipt.Operation == ReceiptOperation.Sale)
            {
                salesCount++;
                sales += receipt.Total.Rubles;
            }
            else if (receipt.Operation == ReceiptOperation.Return)
            {
                returnsCount++;
                returns += receipt.Total.Rubles;
            }
        }

        return new StatsReport(receiptCount, pending, salesCount, returnsCount, settlements, new Money(sales), new Money(returns));
    }
}
