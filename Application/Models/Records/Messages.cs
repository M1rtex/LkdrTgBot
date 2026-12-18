namespace Application.Models;

public enum NotificationKind { ReceiptDetailsLoaded, ReceiptSummary }
public enum OutboxStatus { Pending, Processing, Delivered, Failed }

public record OutboxMessage(Guid Id, long UserId, string ReceiptKey, NotificationKind Kind,
    OutboxStatus Status, int Attempts, DateTimeOffset AvailableAt, DateTimeOffset? DeliveredAt, string? LastError);

public record OutboundMessage(long UserId, string Text, string IdempotencyKey);