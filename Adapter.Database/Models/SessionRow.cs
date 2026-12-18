using System;

namespace Adapter.Database;

internal sealed class SessionRow
{
    public long TelegramChatId { get; set; }
    public required string DeviceId { get; set; }
    public required string RefreshToken { get; set; }
    public required string AccessToken { get; set; }
    public DateTimeOffset AccessExpiresAt { get; set; }
}