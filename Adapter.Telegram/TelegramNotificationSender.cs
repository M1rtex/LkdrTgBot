using Application.Interfaces;
using Application.Models;
using Telegram.Bot;

namespace Adapter.Telegram;

public sealed class TelegramNotificationSender(ITelegramBotClient bot) : INotificationSender
{
    public async Task SendAsync(OutboundMessage message, CancellationToken ct) =>
        await bot.SendMessage(message.UserId, message.Text, cancellationToken: ct);
}