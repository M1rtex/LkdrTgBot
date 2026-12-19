using Application.Models;
using Application.Services;
using Application.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Application.Extensions;

public static class BackgroundWorkersExtensions
{
    public static IServiceCollection AddReceiptBackgroundWorkers(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<WorkerOptions>()
            .Bind(configuration.GetSection("Workers"));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<WorkerOptions>>().Value);
        services.AddScoped<ReceiptDetailsEnricher>();
        services.AddScoped<OutboxDispatcher>();
        
        services.AddHostedService<ReceiptDetailsWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        return services;
    }
}
