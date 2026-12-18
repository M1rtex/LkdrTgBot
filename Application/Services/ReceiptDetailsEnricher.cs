using Application.Interfaces;

namespace Application.Services;

public sealed class ReceiptDetailsEnricher(
    IDetailsStore store,
    IReceiptSource source)
{
    public async Task<int> EnrichAsync(long userId, int take, CancellationToken ct)
    {
        var pending = await store.GetPendingDetailsAsync(userId, take, ct);
        var loaded = 0;
        foreach (var item in pending)
        {
            try
            {
                var details = await source.ReadDetailsAsync(userId, item.Key, ct);
                await store.SaveDetailsAsync(userId, item.Key, details, ct);
                loaded++;
            }
            catch (Models.ReceiptSourceException ex) when (ex.Failure == Models.SourceFailure.InvalidResponse)
            {
                await store.MarkDetailsFailedAsync(userId, item.Key, ex.Message, ct);
            }
            catch (Models.ReceiptSourceException)
            {
            }
        }
        return loaded;
    }
}