namespace Application.Models;

public record SyncProgress(int Checked, int Added, int DetailsLoaded, int DetailsPending);