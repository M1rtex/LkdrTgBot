using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Adapter.Telegram;

DotNetEnv.Env.TraversePath().Load();   // переменные из .env

var builder = Host.CreateApplicationBuilder();
builder.Services.AddTelegramAdapter(builder.Configuration);
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(10));

await builder.Build().RunAsync();