using Application.Interfaces;
using Application.Models;

namespace Adapter.Telegram;

public sealed class TelegramNotificationComposer : INotificationComposer
{
    public Task<OutboundMessage> ComposeAsync(NotificationIntent intent, CancellationToken ct)
    {
        var text = intent.Kind switch
        {
            NotificationKind.ReceiptDetailsLoaded => $"Чек загружен: {Mask(intent.ReceiptKey)}. Откройте /receipts.",
            NotificationKind.ReceiptSummary => $"Новый чек доступен: {Mask(intent.ReceiptKey)}. Откройте /receipts.",
            _ => "Появилось новое уведомление. Откройте /receipts."
        };
        return Task.FromResult(new OutboundMessage(intent.UserId, text, intent.ReceiptKey));
    }

    private static string Mask(string value) => value.Length <= 8 ? "***" : $"{value[..4]}...{value[^4..]}";
}