namespace Core.Models;


public record StatsReceipt(
    DateTime PurchasedAt,
    Money Total,
    ReceiptOperation Operation,
    bool HasDetails);

public record StatsReport(
    int ReceiptCount,
    int PendingDetailsCount,
    int SalesCount,
    int ReturnsCount,
    Money Sales,
    Money Returns)
{
    public Money Net => new(Sales.Rubles - Returns.Rubles);
}

public static class StatsCalculator
{
    public static StatsReport Calculate(IEnumerable<StatsReceipt> receipts)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        var receiptCount = 0;
        var pending = 0;
        var salesCount = 0;
        var returnsCount = 0;
        decimal sales = 0, returns = 0;

        foreach (var receipt in receipts)
        {
            receiptCount++;
            if (!receipt.HasDetails)
                pending++;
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

        return new StatsReport(receiptCount, pending, salesCount, returnsCount, new Money(sales), new Money(returns));
    }
}
