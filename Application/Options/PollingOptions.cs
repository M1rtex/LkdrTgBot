using System.ComponentModel.DataAnnotations;

namespace Application.Options;

public sealed class PollingOptions
{
    public const string SectionName = "Polling";

    [Range(10, 86_400)]
    public int IntervalSeconds { get; init; } = 300;
}