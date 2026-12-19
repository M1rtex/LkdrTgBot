using System;

namespace Adapter.Database;

internal sealed class SyncStateRow
{
    public long UserId { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public bool BackfillCompleted { get; set; }
}