using System.Globalization;
using System.Text;
using Application;
using Domain;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace Adapter.Telegram;

internal sealed class ReceiptCommands(GetRecentReceipts getRecentReceipts, GetReceiptDetails getReceiptDetails, ILogger<ReceiptCommands> logger)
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
                return $"{index + 1}. {date} — {merchant} — {total} ₽  \n> /receipt {receipt.Key}\n";
            });
            await client.SendMessage(chatId, "Последние чеки ФНС\n\n" + string.Join('\n', lines), cancellationToken: ct);
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Запрос чеков не выполнен. {Reason}", ex.Message);
            await client.SendMessage(chatId, "Не удалось получить чеки из ФНС.", cancellationToken: ct);
        }
    }
    
    public async Task ShowReceiptDetailsAsync(
        ITelegramBotClient client,
        long chatId,
        long userId,
        string key,
        CancellationToken ct)
    {
        try
        {
            var details = await getReceiptDetails.ExecuteAsync(userId, key, ct);
            var culture = CultureInfo.GetCultureInfo("ru-RU");

            var merchant = string.IsNullOrWhiteSpace(details.Merchant)
                ? "Магазин не указан"
                : details.Merchant.Length > 200
                    ? details.Merchant[..200] + "…"
                    : details.Merchant;

            var operation = details.Operation switch
            {
                ReceiptOperation.Sale => "Приход",
                ReceiptOperation.Return => "Возврат прихода",
                ReceiptOperation.Other => "Другая операция",
                _ => null
            };

            var sb = new StringBuilder();
            sb.AppendLine(merchant);
            sb.AppendLine($"Дата: {details.PurchasedAt.ToString("dd.MM.yyyy HH:mm", culture)}");
            if (operation is not null)
                sb.AppendLine($"Операция: {operation}");

            sb.AppendLine();
            sb.AppendLine("Позиции:");

            for (var i = 0; i < details.Items.Count; i++)
            {
                var item = details.Items[i];
                var name = item.Name.Length > 150 ? item.Name[..150] + "…" : item.Name;
                var qty = item.Quantity.ToString("0.###", culture);
                var price = item.UnitPrice.Rubles.ToString("N2", culture);
                var sum = item.LineTotal.Rubles.ToString("N2", culture);

                var line = $"{i + 1}. {name}  {qty} × {price} = {sum} ₽";

                // Защита от превышения лимита Telegram
                if (sb.Length + line.Length + 60 > 4096)
                {
                    var remaining = details.Items.Count - i;
                    sb.AppendLine($"… и ещё {remaining} поз.");
                    break;
                }

                sb.AppendLine(line);
            }

            sb.AppendLine();
            sb.Append($"Итого: {details.Total.Rubles.ToString("N2", culture)} ₽");

            await client.SendMessage(chatId, sb.ToString(), cancellationToken: ct);
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Запрос деталей чека {Key} не выполнен. {Reason}", key, ex.Message);
            await client.SendMessage(chatId, "Не удалось получить детали чека из ФНС.", cancellationToken: ct);
        }
    }
}
