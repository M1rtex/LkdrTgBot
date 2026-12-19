namespace Application.Models;

public record StatsReport(
    int ReceiptCount,
    int PendingDetailsCount,
    int SalesCount,
    int ReturnsCount,
    int AdvanceSettlementsCount,
    Money Sales,
    Money Returns)
{
    public Money Net => new(Sales.Rubles - Returns.Rubles);
}