using Application.Models;

namespace Application.Interfaces;

public interface ILkdrAuthenticator
{
    Task<LkdrSession> ImportAsync(string refreshToken, string deviceId, CancellationToken ct);
    Task<LkdrSession> RefreshAsync(LkdrSession session, CancellationToken ct);
}