using System;
using Application.Models;

namespace Adapter.Database;

internal sealed class AccountRow
{
    public Guid Id { get; set; }
    public long TelegramChatId { get; set; }
    public AccountStatus Status { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
}
