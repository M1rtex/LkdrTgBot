namespace Application.Models;

public record PriceRecord(
    Guid ItemId, string ProductKey, string Name, DateTime PurchasedAt,
    string Merchant, decimal Quantity, Money UnitPrice);