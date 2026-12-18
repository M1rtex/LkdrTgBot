namespace Application.Models;

public record StatsReceipt(
    DateTime PurchasedAt,
    Money Total,
    ReceiptOperation Operation,
    bool HasDetails,
    bool IsAdvanceSettlement);