using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Adapter.Telegram;

internal sealed class UpdateReceiver(
    ITelegramBotClient bot,
    IServiceScopeFactory scopeFactory,
    ILogger<UpdateReceiver> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<long, Lazy<Task>> activeSyncs = new();
    private string? botUsername;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var me = await bot.GetMe(ct);
        botUsername = me.Username;
        logger.LogInformation("Bot @{Username} started", botUsername);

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
            await Task.WhenAll(activeSyncs.Values.Select(job => job.Value));
        }
    }

    // Ya v **** technologia
    private Task HandleUpdateAsync(ITelegramBotClient client, Update update, CancellationToken ct) =>
        update switch
        {
            { Message: { Chat.Type: ChatType.Private, From: not null, Text: not null } msg }
                => HandlePrivateMessageAsync(client, msg, ct),

            { CallbackQuery: { Message.Chat.Type: ChatType.Private, Data: not null } cb }
                => HandleCallbackQueryAsync(client, cb, ct),

            _ => Task.CompletedTask
        };

    private async Task HandlePrivateMessageAsync(ITelegramBotClient client, Message message, CancellationToken ct)
    {
        var senderId = message.From!.Id;
        var chatId = message.Chat.Id;
        var (command, arguments) = ReceiptCommands.ParseCommand(message.Text, botUsername);

        if (command == "/sync")
        {
            StartOrNotifySync(client, chatId, senderId, ct);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var commands = scope.ServiceProvider.GetRequiredService<ReceiptCommands>();
        await commands.HandleAsync(client, message, senderId, command, arguments, ct);
    }

    private void StartOrNotifySync(ITelegramBotClient client, long chatId, long userId, CancellationToken ct)
    {
        var syncJob = new Lazy<Task>(() => RunSyncAsync(client, chatId, userId, ct));

        if (activeSyncs.TryAdd(userId, syncJob))
        {
            _ = syncJob.Value;
        }
        else
        {
            _ = client.SendMessage(chatId, "Ваши чеки уже загружаются.", cancellationToken: ct);
        }
    }

    private async Task HandleCallbackQueryAsync(ITelegramBotClient client, CallbackQuery callback, CancellationToken ct)
    {
        await client.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

        await using var scope = scopeFactory.CreateAsyncScope();
        var commands = scope.ServiceProvider.GetRequiredService<ReceiptCommands>();
        await commands.HandleCallbackAsync(client, callback.Message!.Chat.Id, callback.From.Id, callback.Data!, ct);
    }

    private async Task RunSyncAsync(ITelegramBotClient client, long chatId, long userId, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var commands = scope.ServiceProvider.GetRequiredService<ReceiptCommands>();
            await commands.SyncAsync(client, chatId, userId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // игнорируем
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось закончить загрузку чеков для {UserId}", userId);
            try
            {
                await client.SendMessage(chatId, "Не удалось закончить загрузку. Повторите /sync позже.", cancellationToken: ct);
            }
            catch (Exception sendEx)
            {
                logger.LogWarning(sendEx, "Не удалось отправить сообщение об ошибке в чат {ChatId}", chatId);
            }
        }
        finally
        {
            activeSyncs.TryRemove(userId, out _);
        }
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient client, Exception error, CancellationToken ct)
    {
        logger.LogError(error, "Telegram polling ERROR");
        return Task.CompletedTask;
    }
}