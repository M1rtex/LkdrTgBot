using Application.Models;

namespace Application.Interfaces;

public sealed record ReceiptPage(IReadOnlyList<ReceiptSummary> Receipts, bool HasMore, int? TotalCount = null);