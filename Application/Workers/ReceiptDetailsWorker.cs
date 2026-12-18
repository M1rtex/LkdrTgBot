using Application.Interfaces;
using Application.Models;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Application.Workers;

public sealed class ReceiptDetailsWorker(
    IServiceScopeFactory scopes,
    WorkerOptions options,
    ILogger<ReceiptDetailsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);
        while (await WaitSafeAsync(timer, stopToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var enricher = scope.ServiceProvider.GetRequiredService<ReceiptDetailsEnricher>();
                var accountIds = scope.ServiceProvider.GetService<IAccountIdSource>();
                if (accountIds is null)
                    continue;

                foreach (var accountId in await accountIds.GetActiveAccountIdsAsync(stopToken))
                    await enricher.EnrichAsync(accountId, options.SafeBatchSize, stopToken);
            }
            catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Receipt details worker failed");
            }
        }
    }

    private static async Task<bool> WaitSafeAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return false; }
    }
}


