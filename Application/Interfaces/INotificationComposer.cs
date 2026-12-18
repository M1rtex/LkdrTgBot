using Application.Models;

namespace Application.Interfaces;

public interface INotificationComposer
{
    Task<OutboundMessage> ComposeAsync(NotificationIntent intent, CancellationToken ct);
}