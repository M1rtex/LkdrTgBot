using System.Globalization;
using Application;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace Adapter.Telegram;

internal sealed class ReceiptCommands(GetRecentReceipts getRecentReceipts, ILogger<ReceiptCommands> logger)
{
    public static (string Command, string? Arguments) ParseCommand(string messageText, string? botUsername)
    {
        var parts = messageText.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return ("", null);

        var command = parts[0].Split('@', 2);
        if (command.Length == 2 && !command[1].Equals(botUsername, StringComparison.OrdinalIgnoreCase))
            return ("", null);

        return (command[0], parts.Length == 2 ? parts[1] : null);
    }

    public Task StartAsync(ITelegramBotClient client, long chatId, long userId, CancellationToken ct) =>
        client.SendMessage(chatId,
            $"Отправьте /receipts, чтобы увидеть последние 10 чеков, или /receipts 3, чтобы увидеть три.\nВаш Telegram ID: {userId}",
            cancellationToken: ct);

    public async Task ShowReceiptsAsync(ITelegramBotClient client, long chatId, long userId, int count, CancellationToken ct)
    {
        try
        {
            var receipts = await getRecentReceipts.ExecuteAsync(userId, count, ct);
            if (receipts.Count == 0)
            {
                await client.SendMessage(chatId, "В ФНС пока нет чеков.", cancellationToken: ct);
                return;
            }

            var culture = CultureInfo.GetCultureInfo("ru-RU");
            var lines = receipts.Select((receipt, index) =>
            {
                var merchant = receipt.Merchant.Length > 200 ? receipt.Merchant[..200] + "…" : receipt.Merchant;
                var date = receipt.PurchasedAt.ToString("dd.MM.yyyy HH:mm", culture);
                var total = receipt.Total.Rubles.ToString("N2", culture);
                return $"{index + 1}. {date} — {merchant} — {total} ₽";
            });
            await client.SendMessage(chatId, "Последние чеки ФНС\n\n" + string.Join('\n', lines), cancellationToken: ct);
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Запрос чеков не выполнен. {Reason}", ex.Message);
            await client.SendMessage(chatId, "Не удалось получить чеки из ФНС.", cancellationToken: ct);
        }
    }
}
