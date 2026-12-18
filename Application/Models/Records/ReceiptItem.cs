using Adapter.Database.Extensions;

namespace Application.Models;

public record ReceiptItem(string Name, decimal Quantity, Money UnitPrice, Money LineTotal, int? PaymentType)
{
    public string ProductKey => Name.NormalizeProductName();

    public bool HasComparablePrice =>
        Quantity > 0 && LineTotal.Rubles >= 0 && ProductKey.Length > 0 &&
        PaymentType is not (1 or 2 or 3);
}