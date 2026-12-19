namespace Application.Models;

public sealed record SavedReceipt(
    Guid Id, DateTime PurchasedAt, string Merchant, Money Total, bool HasDetails);