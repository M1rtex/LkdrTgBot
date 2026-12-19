using System.Collections.Concurrent;
using Adapter.Telegram;
using Application.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Adapters.Telegram;

internal sealed class UpdateReceiver(
    ITelegramBotClient bot,
    IServiceScopeFactory scopes,
    ILogger<UpdateReceiver> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<long, Lazy<Task>> syncs = new();
    private string? botName;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var me = await bot.GetMe(ct);
        botName = me.Username;
        logger.LogInformation("Bot @{Username} started", botName);

        var options = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery]
        };

        try
        {
            await bot.ReceiveAsync(HandleUpdateAsync, HandlePollingErrorAsync, options, ct);
        }
        finally
        {
            await Task.WhenAll(syncs.Values.Select(job => job.Value));
        }
    }

    private async Task HandleUpdateAsync(ITelegramBotClient client, Update update, CancellationToken ct)
    {
        try
        {
            if (update.Message is { Chat.Type: ChatType.Private, From: { } sender, Text: { } text } message)
            {
                var (command, arguments) = ReceiptService.ParseCommand(text, botName);
                if (command == "/sync")
                {
                    var job = new Lazy<Task>(() => RunSyncAsync(client, message.Chat.Id, sender.Id, ct));
                    if (syncs.TryAdd(sender.Id, job))
                        _ = job.Value;
                    else
                        await client.SendMessage(message.Chat.Id, "Ваши чеки уже загружаются.", cancellationToken: ct);
                    return;
                }

                await using var scope = scopes.CreateAsyncScope();
                var commands = scope.ServiceProvider.GetRequiredService<ReceiptService>();
                await commands.HandleAsync(client, message, sender.Id, command, arguments, ct);
            }
            else if (update.CallbackQuery is { Message.Chat.Type: ChatType.Private, Data: { } data } callback)
            {
                await client.AnswerCallbackQuery(callback.Id, cancellationToken: ct);
                await using var scope = scopes.CreateAsyncScope();
                var commands = scope.ServiceProvider.GetRequiredService<ReceiptService>();
                await commands.HandleCallbackAsync(client, callback.Message.Chat.Id, callback.From.Id, data, ct);
            }
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Не удалось получить чеки. Причина: {Reason}", ex.Failure);
            var chatId = update.Message?.Chat.Id ?? update.CallbackQuery?.Message?.Chat.Id;
            if (chatId.HasValue)
                await SendReplyAsync(client, chatId.Value, ErrorMessage(ex.Failure), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при обработке обновления Telegram ({ErrorType})", ex.GetType().Name);
        }
    }

    private async Task RunSyncAsync(ITelegramBotClient client, long chatId, long userId, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var commands = scope.ServiceProvider.GetRequiredService<ReceiptService>();
            await commands.SyncAsync(client, chatId, userId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (ReceiptSourceException ex)
        {
            logger.LogWarning("Синхронизация не удалась. Причина: {Reason}", ex.Failure);
            await TrySendMessageAsync(client, chatId, ErrorMessage(ex.Failure), ct);
        }
        catch (Exception ex)
        {
            logger.LogError("Receipt sync failed ({ErrorType})", ex.GetType().Name);
            await TrySendMessageAsync(client, chatId, "Не удалось закончить загрузку. Повторите /sync позже.", ct);
        }
        finally
        {
            syncs.TryRemove(userId, out _);
        }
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

    private async Task TrySendMessageAsync(ITelegramBotClient client, long chatId, string text, CancellationToken ct)
    {
        try
        {
            await SendReplyAsync(client, chatId, text, ct);
        }
        catch (Exception sendError)
        {
            logger.LogWarning("Could not send sync status ({ErrorType})", sendError.GetType().Name);
        }
    }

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
        logger.LogError(error, "Telegram polling failed ({ErrorType})", error.GetType().Name);
        return Task.CompletedTask;
    }
}