namespace Application.Models;

public record Account(
    AccountId Id,
    long TelegramChatId,
    AccountStatus Status,
    DateTimeOffset? LastSyncedAt);