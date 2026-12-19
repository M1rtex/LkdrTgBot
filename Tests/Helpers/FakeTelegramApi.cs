using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;

namespace Tests.Helpers;

internal sealed class FakeTelegramApi : HttpMessageHandler
{
    private readonly Channel<object> updates = Channel.CreateUnbounded<object>();
    private readonly Channel<JsonElement> messages = Channel.CreateUnbounded<JsonElement>();
    private int updateId;

    public void Command(long userId, string text)
    {
        var message = new { message_id = 1, date = 1770000000, chat = Chat(userId), from = User(userId), text };
        updates.Writer.TryWrite(new { update_id = ++updateId, message });
    }

    public void Click(long userId, string data)
    {
        var callback = new
        {
            id = Guid.NewGuid().ToString(),
            from = User(userId),
            message = new { message_id = 1, date = 1770000000, chat = Chat(userId) },
            chat_instance = "test",
            data
        };
        updates.Writer.TryWrite(new { update_id = ++updateId, callback_query = callback });
    }

    public async Task<string> ReadTextAsync(CancellationToken ct)
    {
        var message = await messages.Reader.ReadAsync(ct);
        return message.GetProperty("text").GetString()!;
    }

    public async Task<(string Text, string Data)> ReadButtonAsync(CancellationToken ct)
    {
        var message = await messages.Reader.ReadAsync(ct);
        var button = message.GetProperty("reply_markup").GetProperty("inline_keyboard")[0][0];
        return (button.GetProperty("text").GetString()!, button.GetProperty("callback_data").GetString()!);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var method = request.RequestUri!.Segments[^1].ToLowerInvariant();
        object result;
        switch (method)
        {
            case "getme":
                result = new { id = 123456, is_bot = true, first_name = "Demo", username = "demo_bot" };
                break;
            case "getupdates":
                result = new[] { await updates.Reader.ReadAsync(ct) };
                break;
            case "answercallbackquery":
                result = true;
                break;
            case "sendmessage":
                var message = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
                await messages.Writer.WriteAsync(message, ct);
                result = new { message_id = 1, date = 1770000000, chat = Chat(long.Parse(message.GetProperty("chat_id").ToString())) };
                break;
            default:
                throw new InvalidOperationException($"Неизвестный метод Telegram: {method}");
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { ok = true, result })
        };
    }

    private static object User(long id) => new { id, is_bot = false, first_name = "Тест" };
    private static object Chat(long id) => new { id, type = "private" };
}
