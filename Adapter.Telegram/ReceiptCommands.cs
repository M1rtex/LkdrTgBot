using System.Globalization;
using System.Text;
using Core.Models;
using Core.Services;

namespace Adapter.Telegram;

internal sealed class ReceiptCommands(ReceiptService receipts)
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private const int MaxCount = ReceiptService.MaxCount;

    public async Task<string?> HandleAsync(long userId, string text, string? botUsername, CancellationToken ct)
    {
        var parts = text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return null;

        var command = parts[0].Split('@', 2);
        if (command.Length == 2 && !command[1].Equals(botUsername, StringComparison.OrdinalIgnoreCase))
            return null;

        var argument = parts.Length == 2 ? parts[1].Trim() : "";
        switch (command[0])
        {
            case "/start":
                return $"/receipts — последние {MaxCount} чеков\n" +
                       "/receipts 3 — последние 3 чека\n" +
                       "/receipt 1 — первый чек с товарами\n" +
                       $"/receipt <ключ> — чек по ключу\n\nВаш Telegram ID: {userId}";
            case "/receipts":
                return await ShowListAsync(userId, argument, ct);
            case "/receipt":
                return await ShowReceiptAsync(userId, argument, ct);
            default:
                return null;
        }
    }

    private async Task<string> ShowListAsync(long userId, string argument, CancellationToken ct)
    {
        var count = MaxCount;
        if (argument.Length > 0 && (!int.TryParse(argument, out count) || count < 1 || count > MaxCount))
            return $"Укажите число от 1 до {MaxCount}, например /receipts 3.";

        var list = await receipts.GetRecentAsync(userId, count, ct);
        if (list.Count == 0)
            return "В ФНС пока нет чеков.";

        var text = new StringBuilder("Последние чеки ФНС\n");
        for (var i = 0; i < list.Count; i++)
        {
            var receipt = list[i];
            var total = receipt.Total.Rubles.ToString("N2", Russian);
            text.AppendLine();
            text.AppendLine($"{i + 1}. {receipt.PurchasedAt:dd.MM.yyyy HH:mm} — {receipt.Merchant} — {total} ₽");
            text.AppendLine($"/receipt key:{receipt.Key}");
        }
        return text.ToString();
    }

    private async Task<string> ShowReceiptAsync(long userId, string argument, CancellationToken ct)
    {
        if (argument.Length == 0)
            argument = "1";

        if (int.TryParse(argument, out var number))
        {
            if (number < 1 || number > MaxCount)
                return $"Укажите номер чека от 1 до {MaxCount}.";

            var receipt = await receipts.GetByNumberAsync(userId, number, ct);
            if (receipt is null)
                return "Чека с таким номером нет в списке.";

            return $"Чек №{number}\n" + FormatReceipt(receipt);
        }

        // Префикс позволяет отличить числовой ключ ФНС от номера в списке.
        var key = argument.StartsWith("key:", StringComparison.Ordinal) ? argument[4..].Trim() : argument;
        if (key.Length == 0)
            return "Укажите ключ чека.";

        var details = await receipts.GetByKeyAsync(userId, key, ct);
        return FormatReceipt(details);
    }

    private static string FormatReceipt(ReceiptDetails receipt)
    {
        var text = new StringBuilder();
        text.AppendLine(receipt.Merchant);
        text.AppendLine($"Дата: {receipt.PurchasedAt:dd.MM.yyyy HH:mm}");
        if (receipt.Operation == ReceiptOperation.Sale)
            text.AppendLine("Операция: Приход");
        if (receipt.Operation == ReceiptOperation.Return)
            text.AppendLine("Операция: Возврат прихода");
        if (receipt.Operation == ReceiptOperation.Other)
            text.AppendLine("Операция: Другая операция");

        text.AppendLine();
        foreach (var item in receipt.Items)
        {
            var quantity = item.Quantity.ToString(Russian);
            var price = item.UnitPrice.Rubles.ToString("N2", Russian);
            var sum = item.LineTotal.Rubles.ToString("N2", Russian);
            text.AppendLine($"{item.Name} — {quantity} × {price} ₽ = {sum} ₽");
        }

        text.Append("Итого: " + receipt.Total.Rubles.ToString("N2", Russian) + " ₽");
        return text.ToString();
    }
}
