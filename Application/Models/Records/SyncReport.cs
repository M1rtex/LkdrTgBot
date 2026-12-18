namespace Application.Models;

public record SyncReport(int Added, int DetailsLoaded, int DetailsPending, SourceFailure? Failure);