using System.ComponentModel.DataAnnotations;

namespace Application.Options;

public sealed class LkdrOptions
{
    public const string SectionName = "Lkdr";

    [Required]
    [RegularExpression("^(Real|Fake)$", ErrorMessage = "Lkdr:Mode должен быть 'Real' или 'Fake'.")]
    public string Mode { get; init; } = "Fake";

    [Required, Url]
    public string BaseUrl { get; init; } = "https://lkdr.nalog.ru";

    [Range(1, 50)]
    public int PageSize { get; init; } = 10;

    [Range(1, 100)]
    public int MaxPagesPerRun { get; init; } = 5;

    [Range(1, 20)]
    public int DetailsRequestsPerSecond { get; init; } = 2;

    [Range(10, 600)]
    public int AccessTokenRefreshSeconds { get; init; } = 60;

    [Required(AllowEmptyStrings = false)]
    public string UserAgent { get; init; } = string.Empty;
}