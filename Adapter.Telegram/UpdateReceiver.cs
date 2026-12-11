using Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Adapter.Telegram;

internal sealed class UpdateReceiver(
    ITelegramBotClient bot,
    ReceiptCommands commands,
    ILogger<UpdateReceiver> logger) : BackgroundService
{
    private string? botUsername;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var me = await bot.GetMe(ct);
        botUsername = me.Username;
        logger.LogInformation("Bot @{Username} started", botUsername);

        await bot.ReceiveAsync(HandleUpdateAsync, HandlePollingErrorAsync,
            new ReceiverOptions { AllowedUpdates = [UpdateType.Message] }, ct);
    }

    private async Task HandleUpdateAsync(ITelegramBotClient client, Update update, CancellationToken ct)
    {
        var message = update.Message;
        if (message?.Chat.Type != ChatType.Private || message.From is null || message.Text is null)
            return;

        var chatId = message.Chat.Id;
        var userId = message.From.Id;
        var (command, arguments) = ReceiptCommands.ParseCommand(message.Text, botUsername);

        switch (command)
        {
            case "/start":
                await commands.StartAsync(client, chatId, userId, ct);
                break;

            case "/receipts":
                var count = GetRecentReceipts.MaxCount;
                if (arguments is not null &&
                    (!int.TryParse(arguments, out count) || count is < 1 or > GetRecentReceipts.MaxCount))
                {
                    await client.SendMessage(chatId, "Укажите число от 1 до 10, например /receipts 3.", cancellationToken: ct);
                    return;
                }

                await commands.ShowReceiptsAsync(client, chatId, userId, count, ct);
                break;

            case "/receipt":
                if (string.IsNullOrWhiteSpace(arguments))
                {
                    await client.SendMessage(chatId, "Укажите ключ чека, например /receipt <key>.", cancellationToken: ct);
                    return;
                }

                await commands.ShowReceiptDetailsAsync(client, chatId, userId, arguments.Trim(), ct);
                break;
        }
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient client, Exception error, CancellationToken ct)
    {
        logger.LogError(error, "Ошибка при обработке обновлений Telegram");
        return Task.CompletedTask;
    }
}
