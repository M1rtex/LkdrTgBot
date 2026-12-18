using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace Adapter.Telegram;

public static class DependencyInjection
{
    public static void AddTelegramAdapter(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelegramOptions>()
            .Bind(configuration.GetSection("Telegram"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BotToken), "Укажите Telegram__BotToken в .env.")
            .ValidateOnStart();

        services.AddSingleton<ITelegramBotClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<TelegramOptions>>().Value;
            return new TelegramBotClient(options.BotToken);
        });

        services.AddSingleton<ReceiptCommands>();
        services.AddHostedService<UpdateReceiver>();
    }
}
