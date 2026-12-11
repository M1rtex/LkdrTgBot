using System.Globalization;
using Adapter.Lkdr;
using Adapter.Telegram;
using Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

DotNetEnv.Env.TraversePath().Load();

var builder = Host.CreateApplicationBuilder(args);
var tokens = new Dictionary<long, string>();
foreach (var session in builder.Configuration.GetSection("Lkdr:Sessions").GetChildren())
{
    if (!long.TryParse(session.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
        throw new InvalidOperationException("В Lkdr:Sessions должен быть указан числовой Telegram ID.");

    var token = session["AccessToken"];
    if (!string.IsNullOrWhiteSpace(token))
        tokens.Add(userId, token.Trim());
}

var useSystemProxy = builder.Configuration.GetValue("Lkdr:UseSystemProxy", true);
builder.Services.AddSingleton<IReceiptSource>(_ => new LkdrReceiptSource(
    new HttpClient(new HttpClientHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        UseProxy = useSystemProxy
    })
    {
        BaseAddress = new Uri("https://mco.nalog.ru/api/"),
        Timeout = TimeSpan.FromSeconds(30)
    }, tokens));
builder.Services.AddSingleton<GetRecentReceipts>();
builder.Services.AddSingleton<GetReceiptDetails>();
builder.Services.AddTelegramAdapter(builder.Configuration);
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(10));

using var host = builder.Build();
await host.RunAsync();
