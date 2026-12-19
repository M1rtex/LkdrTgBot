using Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Adapter.Lkdr;

public static class DependencyInjection
{
    public static IServiceCollection AddLkdrAdapter(this IServiceCollection s, IConfiguration c)
    {
        var tokens = c.GetSection("Lkdr:Sessions").GetChildren().ToDictionary(x => long.Parse(x.Key),
            x => x["AccessToken"] ?? "");
        s.AddScoped<ILkdrAuthenticator>(_ =>
            new LkdrAuthenticator(new HttpClient { BaseAddress = new Uri(c["Lkdr:BaseUrl"] ?? "https://lkdr.nalog.ru/api/") }));
        s.AddSingleton<IReceiptSource>(_ =>
            new LkdrReceiptSource(new HttpClient { BaseAddress = new Uri(c["Lkdr:BaseUrl"] ?? "https://mco.nalog.ru/api/") }, tokens));
        return s;
    }
}