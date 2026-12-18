using Adapters.Telegram;
using Application.Interfaces;
using Application.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace Adapter.Telegram;

public static class DependencyInjection
{
    public static IServiceCollection AddTelegramAdapter(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection(TelegramOptions.SectionName))
            .ValidateOnStart();


        services.AddSingleton<ITelegramBotClient>(sp =>
            new TelegramBotClient(sp.GetRequiredService<IOptions<TelegramOptions>>().Value.BotToken));
        services.AddScoped<INotificationComposer, TelegramNotificationComposer>();
        services.AddScoped<INotificationSender, TelegramNotificationSender>();
        services.AddScoped<ReceiptService>();
        services.AddHostedService<UpdateReceiver>();
        return services;
    }
}