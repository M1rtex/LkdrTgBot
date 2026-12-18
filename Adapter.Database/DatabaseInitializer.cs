using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Adapter.Database;

public sealed class DatabaseInitializer(
    IDbContextFactory<ReceiptDbContext> contexts,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (!options.Value.ApplyMigrations)
            return;

        await using var db = await contexts.CreateDbContextAsync(ct);
        if (!db.Database.GetMigrations().Any())
        {
            await db.Database.EnsureCreatedAsync(ct);
            logger.LogInformation("Database schema created from the EF model");
            return;
        }

        await db.Database.MigrateAsync(ct);
        logger.LogInformation("Database schema is up to date");
    }
}