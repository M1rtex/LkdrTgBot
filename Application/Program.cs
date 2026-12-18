using Adapter.Lkdr;
using Adapter.Telegram;
using Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

DotNetEnv.Env.TraversePath().Load();

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddSingleton<ReceiptService>();
builder.Services.AddLkdr(builder.Configuration);
builder.Services.AddTelegramAdapter(builder.Configuration);

using var app = builder.Build();
await app.RunAsync();
