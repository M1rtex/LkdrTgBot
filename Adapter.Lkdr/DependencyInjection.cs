using Core.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Adapter.Lkdr;

public static class DependencyInjection
{
    public static void AddLkdr(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LkdrOptions>()
            .Bind(configuration.GetSection("Lkdr"))
            .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var url)
                && url.Scheme == Uri.UriSchemeHttps, "Проверьте адрес ФНС в Lkdr:BaseUrl.")
            .Validate(options => options.TimeoutSeconds > 0, "Тайм-аут ФНС должен быть положительным.")
            .ValidateOnStart();

        services.AddSingleton<IReceiptSource>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<LkdrOptions>>().Value;
            var tokens = new Dictionary<long, string>();
            foreach (var session in options.Sessions)
            {
                if (!long.TryParse(session.Key, out var userId) || userId <= 0)
                    throw new InvalidOperationException("В Lkdr:Sessions нужен числовой Telegram ID.");

                tokens.Add(userId, session.Value.AccessToken.Trim());
            }

            var handler = new HttpClientHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
                UseProxy = options.UseSystemProxy
            };
            var http = new HttpClient(handler)
            {
                BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
            };
            return new LkdrReceiptSource(http, tokens);
        });
    }
}
