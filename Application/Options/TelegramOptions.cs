using System.ComponentModel.DataAnnotations;

namespace Application.Options;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    [Required(AllowEmptyStrings = false, ErrorMessage = "Telegram:BotToken обязателен.")]
    public string? BotToken { get; init; }
}
