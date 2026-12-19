using Application.Models;

namespace Application.Interfaces;

public interface INotificationSender
{
    Task SendAsync(OutboundMessage message, CancellationToken ct);
}