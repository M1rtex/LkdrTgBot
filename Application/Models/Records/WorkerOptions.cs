namespace Application.Models;

public sealed record WorkerOptions(
    int BatchSize = 32,
    int PollSeconds = 5,
    int MaxAttempts = 8,
    int LeaseSeconds = 300)
{
    public int SafeBatchSize => BatchSize is > 0 and <= 1000 ? BatchSize : 32;
    public TimeSpan PollInterval => TimeSpan.FromSeconds(PollSeconds is > 0 and <= 3600 ? PollSeconds : 5);
    public TimeSpan LeaseDuration => TimeSpan.FromSeconds(LeaseSeconds is > 0 and <= 86_400 ? LeaseSeconds : 300);
}