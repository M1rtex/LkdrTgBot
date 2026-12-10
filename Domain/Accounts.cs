namespace Domain;

public enum AccountStatus
{
    Active,
    AuthRequired,
    Paused
}

public readonly record struct AccountId(Guid Value)
{
    public static AccountId New() => new(Guid.NewGuid());
}

public record Account(
    AccountId Id,
    long TelegramChatId,
    AccountStatus Status,
    DateTimeOffset? LastSyncedAt);

public record LkdrSession(
    string DeviceId,
    string RefreshToken,
    string AccessToken,
    DateTimeOffset AccessExpiresAt)
{
    public override string ToString() => $"LkdrSession(DeviceId={DeviceId}, AccessToken=***, RefreshToken=***)";
}

public record SyncState(DateTimeOffset? LastSuccessAt, bool BackfillCompleted);
