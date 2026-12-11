using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;

namespace Adapter.Telegram;

public static class DependencyInjection
{
    public static IServiceCollection AddTelegramAdapter(this IServiceCollection services, IConfiguration configuration)
    {
        var botToken = configuration["Telegram:BotToken"];
        if (string.IsNullOrWhiteSpace(botToken))
            throw new InvalidOperationException("Укажите Telegram__BotToken в .env.");

        services.AddSingleton<ITelegramBotClient>(_ => new TelegramBotClient(botToken));
        services.AddSingleton<ReceiptCommands>();
        services.AddHostedService<UpdateReceiver>();
        return services;
    }
}
