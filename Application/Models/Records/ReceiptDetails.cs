namespace Application.Models;

public enum ReceiptOperation
{
    Unknown,
    Sale,
    Return,
    Other
}

public record ReceiptDetails(
    DateTime PurchasedAt,
    string Merchant,
    Money Total,
    ReceiptOperation Operation,
    IReadOnlyList<ReceiptItem> Items)
{
    public FiscalId? FiscalId { get; init; }
    public PaymentDetalization? Payment { get; init; }
}