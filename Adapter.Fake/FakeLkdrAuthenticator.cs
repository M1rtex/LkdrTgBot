using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;

namespace Adapter.Fake;

internal sealed class FakeLkdrAuthenticator : ILkdrAuthenticator
{
    public Task<LkdrSession> ImportAsync(string refreshToken, string deviceId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        return Task.FromResult(new LkdrSession(deviceId, refreshToken, "fake-access-token", DateTimeOffset.UtcNow.AddHours(1)));
    }

    public Task<LkdrSession> RefreshAsync(LkdrSession session, CancellationToken ct) =>
        Task.FromResult(session with { AccessToken = "fake-access-token", AccessExpiresAt = DateTimeOffset.UtcNow.AddHours(1) });
}