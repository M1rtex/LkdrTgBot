using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class SessionStore(ReceiptDbContext db) : ISessionStore
{
    public async Task<LkdrSession> GetAsync(long telegramChatId, CancellationToken ct)
    {
        var row = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(x => x.TelegramChatId == telegramChatId, ct);
        if (row is null) return null;
        return new LkdrSession(row.DeviceId, row.RefreshToken, row.AccessToken, row.AccessExpiresAt);
    }

    public async Task SaveAsync(long telegramChatId, LkdrSession session, CancellationToken ct)
    {
        var row = await db.Sessions.SingleOrDefaultAsync(x => x.TelegramChatId == telegramChatId, ct);
        if (row is null) 
            db.Sessions.Add(new SessionRow
            {
                TelegramChatId = telegramChatId, 
                DeviceId = session.DeviceId, 
                RefreshToken = session.RefreshToken, 
                AccessToken = session.AccessToken, 
                AccessExpiresAt = session.AccessExpiresAt
            });
        else { 
            row.DeviceId = session.DeviceId; row.RefreshToken = session.RefreshToken;
            row.AccessToken = session.AccessToken; row.AccessExpiresAt = session.AccessExpiresAt; 
        }
        await db.SaveChangesAsync(ct); db.ChangeTracker.Clear();
    }

    public async Task DeleteAsync(long telegramChatId, CancellationToken ct) =>
        await db.Sessions.Where(x => x.TelegramChatId == telegramChatId).ExecuteDeleteAsync(ct);
}