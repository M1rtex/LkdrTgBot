using System.ComponentModel.DataAnnotations;

namespace TelegramAdapter;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    [Required(AllowEmptyStrings = false)]
    public string BotToken { get; set; } = "";
}
