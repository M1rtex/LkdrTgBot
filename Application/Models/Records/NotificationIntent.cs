namespace Application.Models;

public sealed record NotificationIntent(long UserId, string ReceiptKey, NotificationKind Kind);
