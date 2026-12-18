using Core;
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

        var options = new ReceiverOptions { AllowedUpdates = [UpdateType.Message] };
        await bot.ReceiveAsync(HandleUpdateAsync, HandlePollingErrorAsync, options, ct);
    }

    private async Task HandleUpdateAsync(ITelegramBotClient client, Update update, CancellationToken ct)
    {
        var message = update.Message;
        if (message?.Chat.Type != ChatType.Private || message.From is null || message.Text is null)
            return;

        string? reply;
        try
        {
            reply = await commands.HandleAsync(message.From.Id, message.Text, botUsername, ct);
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Не удалось получить чеки. Причина: {Reason}", ex.Reason);
            reply = ErrorMessage(ex.Reason);
        }

        if (reply is not null)
            await SendReplyAsync(client, message.Chat.Id, reply, ct);
    }

    private static string ErrorMessage(SourceFailure reason) => reason switch
    {
        SourceFailure.MissingToken => "Для вашего Telegram ID не настроен доступ к ФНС.",
        SourceFailure.Unauthorized => "ФНС отклонила токен. Обновите авторизацию.",
        SourceFailure.Forbidden => "ФНС запретила доступ к чекам.",
        SourceFailure.RateLimited => "Слишком много запросов. Попробуйте позже.",
        SourceFailure.Timeout => "ФНС не ответила вовремя. Попробуйте позже.",
        SourceFailure.InvalidResponse => "Не удалось прочитать ответ ФНС.",
        _ => "ФНС временно недоступна. Попробуйте позже."
    };

    private static async Task SendReplyAsync(ITelegramBotClient client, long chatId, string text, CancellationToken ct)
    {
        const int maxLength = 4000;
        while (text.Length > maxLength)
        {
            var split = text.LastIndexOf('\n', maxLength);
            if (split <= 0)
                split = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;

            await client.SendMessage(chatId, text[..split], cancellationToken: ct);
            text = text[split..].TrimStart('\n');
        }

        if (text.Length > 0)
            await client.SendMessage(chatId, text, cancellationToken: ct);
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient client, Exception error, CancellationToken ct)
    {
        logger.LogError(error, "Ошибка при обработке обновлений Telegram");
        return Task.CompletedTask;
    }
}
