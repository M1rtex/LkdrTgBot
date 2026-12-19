namespace Application.Models;

public enum ReceiptSort { Newest, HighestTotal }

public sealed record ReceiptFilter(DateTime? From, DateTime? Until, string? Merchant, ReceiptSort Sort);