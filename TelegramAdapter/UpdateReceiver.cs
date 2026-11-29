using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace TelegramAdapter;

internal class UpdateReceiver(ITelegramBotClient bot, ILogger<UpdateReceiver> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var me = await bot.GetMe(ct);
        logger.LogInformation("Bot @{Username} started", me.Username);

        var options = new ReceiverOptions { AllowedUpdates = [UpdateType.Message] };
        await bot.ReceiveAsync(HandleUpdate, HandleError, options, ct);
    }

    private Task HandleUpdate(ITelegramBotClient client, Update update, CancellationToken ct)
    {
        if (update.Message is not { Text: { } text } message)
            return Task.CompletedTask;
        
        return Task.CompletedTask;
    }

    private Task HandleError(ITelegramBotClient client, Exception ex, CancellationToken ct)
    {
        logger.LogError(ex, "Telegram polling error");
        return Task.CompletedTask;
    }
}