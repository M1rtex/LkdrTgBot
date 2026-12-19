namespace Application.Models;

public sealed record PendingDetails(long UserId, string Key, DateTime PurchasedAt, bool Suppressed);