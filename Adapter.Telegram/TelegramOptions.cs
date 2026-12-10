using System.ComponentModel.DataAnnotations;

namespace Adapter.Telegram;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    [Required(AllowEmptyStrings = false)]
    public string BotToken { get; set; } = "";
}
