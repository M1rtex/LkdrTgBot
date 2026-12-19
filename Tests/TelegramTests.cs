using Adapter.Database;
using Adapter.Fake;
using Adapter.Telegram;
using Application.Interfaces;
using Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Tests.Helpers;

namespace Tests;

public class TelegramTests
{
    [Fact]
    public async Task PrivateChatSupportsSyncReceiptsPricesAndStats()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct = timeout.Token;
        using var db = TestDatabase.Open();
        using var api = new FakeTelegramApi();
        using var http = new HttpClient(api, disposeHandler: false);
        const string token = "123456:demo_token";
        var config = new ConfigurationManager { ["Telegram:BotToken"] = token };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(db);
        services.AddScoped<IReceiptRepository, ReceiptRepository>();
        services.AddScoped<IBasketRepository, BasketRepository>();
        services.AddScoped<IStatsReceiptReader, StatsReceiptReader>();
        services.AddScoped<StatsService>();
        services.AddScoped<SyncReceipts>();
        services.AddScoped<BasketService>();
        services.AddFakeLkdrAdapter();
        services.AddTelegramAdapter(config);
        services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(token, http));

        await using var provider = services.BuildServiceProvider();
        var receiver = provider.GetRequiredService<IHostedService>();
        await receiver.StartAsync(ct);
        try
        {
            api.Command(1, "/start@demo_bot");
            Assert.Contains("Telegram ID: 1", await api.ReadTextAsync(ct));

            api.Command(1, "/sync");
            Assert.Contains("Загружаю", await api.ReadTextAsync(ct));
            Assert.Contains("Новых чеков: 12", await api.ReadTextAsync(ct));
            Assert.Equal(12, await new ReceiptRepository(db).CountAsync(1, ct));

            api.Command(1, "/receipts 2026-11 sum Север");
            var receipt = await api.ReadButtonAsync(ct);
            Assert.Contains("635,00", receipt.Text);

            api.Click(2, receipt.Data);
            Assert.Contains("Чек не найден", await api.ReadTextAsync(ct));
            api.Click(1, receipt.Data);
            Assert.Contains("Кофе 250 г", await api.ReadTextAsync(ct));

            api.Command(1, "/price кофе");
            var product = await api.ReadButtonAsync(ct);
            api.Click(1, product.Data);
            var prices = await api.ReadTextAsync(ct);
            Assert.Contains("540,00", prices);
            Assert.Contains("500,00", prices);

            api.Command(1, "/stats 2026-11");
            Assert.Contains("Покупки: 6", await api.ReadTextAsync(ct));
        }
        finally
        {
            await receiver.StopAsync(CancellationToken.None);
        }
    }
}
