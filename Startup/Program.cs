using Adapter.Database;
using Adapter.Fake;
using Adapter.Lkdr;
using Adapter.Telegram;
using Application.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services
    .AddAppOptions(builder.Configuration)
    .AddApplication(builder.Configuration)
    .AddDatabaseAdapter(builder.Configuration);

if (string.Equals(builder.Configuration["Lkdr:Mode"], "Real", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddLkdrAdapter(builder.Configuration);
else
    builder.Services.AddFakeLkdrAdapter();

builder.Services.AddTelegramAdapter();
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(10));

using var host = builder.Build();
await host.MigrateDatabaseAsync();
await host.RunAsync();
