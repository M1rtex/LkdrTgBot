using Application.Interfaces;
using Application.Models;

namespace Application.Services;

public sealed class SessionRefreshService(
    ILkdrAuthenticator authenticator,
    ISessionStore sessions,
    IAccountRepository accounts,
    TimeProvider clock)
{
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromMinutes(2);

    public Task<LkdrSession> GetValidAsync(long telegramChatId, CancellationToken ct) =>
        GetSessionAsync(telegramChatId, null, ct);

    public Task<LkdrSession> RefreshAfterRejectionAsync(long telegramChatId, LkdrSession rejectedSession, CancellationToken ct) =>
        GetSessionAsync(telegramChatId, rejectedSession, ct);

    private async Task<LkdrSession> GetSessionAsync(long chatId, LkdrSession? rejectedSession, CancellationToken ct)
    {
        var account = await accounts.GetAsync(chatId, ct);
        if (account?.Status != AccountStatus.Active)
            throw new LkdrAuthRequiredException();

        var current = await sessions.GetAsync(chatId, ct);
        if (current is null)
        {
            await accounts.SetStatusAsync(chatId, AccountStatus.AuthRequired, ct);
            throw new LkdrAuthRequiredException();
        }

        var accessRejected = rejectedSession is not null &&
                             string.Equals(current.AccessToken, rejectedSession.AccessToken, StringComparison.Ordinal);
        if (!accessRejected && current.AccessExpiresAt - clock.GetUtcNow() > RefreshSkew)
            return current;

        try
        {
            var refreshed = await authenticator.RefreshAsync(current, ct);
            await sessions.SaveAsync(chatId, refreshed, CancellationToken.None);
            return refreshed;
        }
        catch (LkdrAuthRejectedException)
        {
            await accounts.SetStatusAsync(chatId, AccountStatus.AuthRequired, CancellationToken.None);
            throw new LkdrAuthRequiredException();
        }
    }
}
