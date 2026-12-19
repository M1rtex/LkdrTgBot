using System.IO;
using System.Threading.Tasks;
using Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Application.Options;
using Application.Services;

namespace Adapter.Database;
public static class DependencyInjection
{
    public static IServiceCollection AddDatabaseAdapter(this IServiceCollection s, IConfiguration c)
    {
        var connectionString = c.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>()?.ConnectionString ?? "Data Source=lkdr.db";
        s.AddDbContextFactory<ReceiptDbContext>(o => o.UseSqlite(connectionString));
        s.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<ReceiptDbContext>>().CreateDbContext());
        s.AddSingleton<DatabaseInitializer>();

        s.AddScoped<IReceiptRepository, ReceiptRepository>();
        s.AddScoped<IBasketRepository, BasketRepository>();
        s.AddScoped<IAccountRepository, AccountRepository>();
        s.AddScoped<ISessionStore, SessionStore>();
        s.AddScoped<ISyncStateStore, SyncStateRepository>();
        s.AddScoped<IStatsReceiptReader, StatsReceiptReader>();
        s.AddScoped<IOutboxStore, OutboxStore>();
        s.AddScoped<IDetailsStore, DetailsStore>();
        s.AddScoped<IAccountIdSource, ActiveAccountIdSource>();
        return s;
    }
    
    public static async Task MigrateDatabaseAsync(this IHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>()
            .InitializeAsync();
    }
}