using Application.Interfaces;
using Application.Models;

namespace Application.Services;

public sealed class OutboxDispatcher(
    IOutboxStore outbox,
    INotificationComposer composer,
    INotificationSender sender)
{
    public async Task<int> DispatchAsync(int take, DateTimeOffset now, CancellationToken ct)
    {
        var messages = await outbox.ClaimAsync(take, now, ct);
        var delivered = 0;
        foreach (var item in messages)
        {
            try
            {
                var outbound = await composer.ComposeAsync(
                    new NotificationIntent(item.UserId, item.ReceiptKey, item.Kind), ct);
                await sender.SendAsync(outbound with { IdempotencyKey = item.ReceiptKey }, ct);
                await outbox.MarkDeliveredAsync(item.Id, now, ct);
                delivered++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var delay = TimeSpan.FromSeconds(Math.Min(300, Math.Pow(2, item.Attempts)));
                await outbox.MarkFailedAsync(item.Id, now + delay, ex.Message, ct);
            }
        }
        return delivered;
    }
}
