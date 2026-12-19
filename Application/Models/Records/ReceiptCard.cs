namespace Application.Models;

public sealed record ReceiptCard(SavedReceipt Receipt, IReadOnlyList<ReceiptItem> Items);