namespace Core.Models;

public readonly record struct Money(decimal Rubles);

public sealed record ReceiptSummary(string Key, DateTime PurchasedAt, string Merchant, Money Total)
{
    public FiscalId? FiscalId { get; init; }
}

public record ReceiptItem(string Name, decimal Quantity, Money UnitPrice, Money LineTotal, int? PaymentType)
{
    public string ProductKey => ProductNames.Normalize(Name);

    public bool HasComparablePrice =>
        Quantity > 0 && LineTotal.Rubles >= 0 && ProductKey.Length > 0 &&
        PaymentType is not (1 or 2 or 3);
}

public enum ReceiptOperation
{
    Unknown,
    Sale,
    Return,
    Other
}

public sealed record ReceiptDetails(
    DateTime PurchasedAt,
    string Merchant,
    Money Total,
    ReceiptOperation Operation,
    IReadOnlyList<ReceiptItem> Items)
{
    public FiscalId? FiscalId { get; init; }
}

public static class ProductNames
{
    public static string Normalize(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
