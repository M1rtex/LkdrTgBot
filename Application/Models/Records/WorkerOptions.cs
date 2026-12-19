namespace Application.Models;

public sealed class WorkerOptions
{
    public int BatchSize { get; set; } = 32;
    public int PollSeconds { get; set; } = 5;
    public int MaxAttempts { get; set; } = 8;
    public int LeaseSeconds { get; set; } = 300;

    public int SafeBatchSize => BatchSize is > 0 and <= 1000 ? BatchSize : 32;
    public TimeSpan PollInterval => TimeSpan.FromSeconds(PollSeconds is > 0 and <= 3600 ? PollSeconds : 5);
    public TimeSpan LeaseDuration => TimeSpan.FromSeconds(LeaseSeconds is > 0 and <= 86_400 ? LeaseSeconds : 300);
}
