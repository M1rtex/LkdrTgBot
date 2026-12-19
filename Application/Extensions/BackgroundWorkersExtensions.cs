using Application.Models;
using Application.Services;
using Application.Workers;
using Microsoft.Extensions.DependencyInjection;

namespace Application.Extensions;

public class BackgroundWorkerOptions
{
    public const string Section = "Workers";
    private int BatchSize { get; set; } = 32;
    private int PollSeconds { get; set; } = 5;
    private int MaxAttempts { get; set; } = 8;
    private int LeaseSeconds { get; set; } = 300;

    public WorkerOptions ToValue() => new(BatchSize, PollSeconds, MaxAttempts, LeaseSeconds);
}

public static class BackgroundWorkersExtensions
{
    public static IServiceCollection AddReceiptBackgroundWorkers(
        this IServiceCollection services,
        Action<BackgroundWorkerOptions>? configure = null)
    {
        var options = new BackgroundWorkerOptions();
        configure?.Invoke(options);
        services.AddSingleton(options.ToValue());
        services.AddScoped<ReceiptDetailsEnricher>();
        services.AddScoped<OutboxDispatcher>();
        
        services.AddHostedService<ReceiptDetailsWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        return services;
    }
}