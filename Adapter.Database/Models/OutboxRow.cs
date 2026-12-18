using System;
using Application.Models;

namespace Adapter.Database;

internal sealed class OutboxRow
{
    public Guid Id { get; set; }
    public long UserId { get; set; }
    public required string ReceiptKey { get; set; }
    public NotificationKind Kind { get; set; }
    public OutboxStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? LastError { get; set; }
}