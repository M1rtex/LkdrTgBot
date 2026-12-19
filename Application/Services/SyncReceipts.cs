using Application.Interfaces;
using Application.Models;

namespace Application.Services;

public sealed class SyncReceipts(IReceiptSource source, IReceiptRepository receipts)
{
    public async Task<SyncReport> RunAsync(
        long userId, CancellationToken ct, Func<SyncProgress, Task>? reportProgress = null)
    {
        var added = 0;
        var loaded = 0;
        var pending = 0;
        var offset = 0;
        Models.SourceFailure? failure = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var storedBeforeRun = await receipts.CountAsync(userId, ct);

        try
        {
            while (true)
            {
                var page = await source.ReadPageAsync(userId, offset, ct);
                var fresh = page.Receipts.Where(receipt => seen.Add(receipt.Key)).ToArray();
                if (page.HasMore && fresh.Length == 0)
                    throw new ReceiptSourceException(SourceFailure.InvalidResponse);

                foreach (var receipt in fresh)
                {
                    var hasDetails = await receipts.HasDetailsAsync(userId, receipt, ct);
                    if (hasDetails is null)
                    {
                        await receipts.AddSummaryAsync(userId, receipt, ct);
                        added++;
                    }

                    if (hasDetails is true)
                        continue;

                    try
                    {
                        var details = await source.ReadDetailsAsync(userId, receipt.Key, ct);
                        await receipts.SaveDetailsAsync(userId, receipt.Key, details, ct);
                        loaded++;
                    }
                    catch (Models.ReceiptSourceException ex)
                    {
                        pending++;
                        failure = ex.Failure;
                        if (failure != Models.SourceFailure.InvalidResponse)
                            return new SyncReport(added, loaded, pending, failure);
                    }
                }

                if (!page.HasMore)
                    break;
                
                if (page.TotalCount is { } totalCount && storedBeforeRun + added >= totalCount && added == 0)
                    break;

                if (reportProgress is not null)
                    await reportProgress(new SyncProgress(seen.Count, added, loaded, pending));

                offset += page.Receipts.Count;
            }
        }
        catch (Models.ReceiptSourceException ex)
        {
            failure = ex.Failure;
        }

        return new SyncReport(added, loaded, pending, failure);
    }
}
