namespace Application.Models;

public record SyncState(DateTimeOffset? LastSuccessAt, bool BackfillCompleted);