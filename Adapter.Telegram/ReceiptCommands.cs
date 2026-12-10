using Telegram.Bot;
using Telegram.Bot.Types;

namespace Adapter.Telegram;

internal class ReceiptCommands
{
    public static (object command, object arguments) ParseCommand(string? messageText, string? botUsername)
    {
        throw new NotImplementedException();
    }

    public async Task HandleAsync(ITelegramBotClient client, Message message, long senderId, object command, object arguments, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task HandleCallbackAsync(ITelegramBotClient client, long chatId, long fromId, string callbackData, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task SyncAsync(ITelegramBotClient client, long chatId, long userId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}