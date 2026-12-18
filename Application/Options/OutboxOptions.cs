using System.ComponentModel.DataAnnotations;

namespace Application.Options;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    [Range(1, 100)]
    public int BatchSize { get; init; } = 20;

    [Range(1, 20)]
    public int MaxAttempts { get; init; } = 5;
}