namespace Application.Models;

public sealed record ReceiptSummary(string Key, DateTime PurchasedAt, string Merchant, Money Total)
{
    public FiscalId? FiscalId { get; init; }
}