using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Core;
using Core.Interfaces;
using Core.Models;
using Core.Services;

namespace Adapter.Lkdr;

public sealed class LkdrReceiptSource(HttpClient http, IReadOnlyDictionary<long, string> tokens)
    : IReceiptSource, IDisposable
{
    public async Task<IReadOnlyList<ReceiptSummary>> ReadRecentAsync(long userId, CancellationToken ct)
    {
        var request = new
        {
            Limit = ReceiptService.MaxCount,
            Offset = 0,
            DateFrom = (string?)null,
            DateTo = (string?)null,
            OrderBy = "CREATED_DATE:DESC",
            Inn = (string?)null,
            KktOwner = (string?)null
        };

        var response = await PostAsync<ReceiptListDto>(userId, LkdrEndpoints.Receipts, request, ct);
        if (response.Receipts is null)
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        var receipts = new List<ReceiptSummary>();
        foreach (var row in response.Receipts)
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Key))
                throw new ReceiptSourceException(SourceFailure.InvalidResponse);

            receipts.Add(new ReceiptSummary(row.Key, ParseDate(row.CreatedDate),
                MerchantName(row.KktOwner), new Money(row.TotalSum)));
        }
        return receipts;
    }

    public async Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct)
    {
        var response = await PostAsync<FiscalDataDto>(userId, LkdrEndpoints.Details, new { Key = key }, ct);
        if (response.Items is null)
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        var items = new List<ReceiptItem>();
        foreach (var item in response.Items)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Name))
                throw new ReceiptSourceException(SourceFailure.InvalidResponse);

            items.Add(new ReceiptItem(item.Name.Trim(), item.Quantity,
                new Money(item.Price), new Money(item.Sum), item.PaymentType));
        }

        var operation = response.OperationType switch
        {
            1 => ReceiptOperation.Sale,
            2 => ReceiptOperation.Return,
            null => ReceiptOperation.Unknown,
            _ => ReceiptOperation.Other
        };

        var merchant = string.IsNullOrWhiteSpace(response.RetailPlace) ? response.User : response.RetailPlace;
        return new ReceiptDetails(ParseDate(response.DateTime), MerchantName(merchant),
            new Money(response.TotalSum), operation, items)
        {
            FiscalId = ReadFiscalId(response)
        };
    }

    private static FiscalId? ReadFiscalId(FiscalDataDto receipt)
    {
        if (string.IsNullOrWhiteSpace(receipt.FiscalDriveNumber) || receipt.FiscalDocumentNumber is null)
            return null;
        if (receipt.FiscalDocumentNumber <= 0)
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        return new FiscalId(receipt.FiscalDriveNumber, receipt.FiscalDocumentNumber.Value);
    }

    private static DateTime ParseDate(string? value)
    {
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        return date.DateTime;
    }

    private static string MerchantName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Магазин не указан" : name.Trim();

    private async Task<T> PostAsync<T>(long userId, string path, object payload, CancellationToken ct)
    {
        if (!tokens.TryGetValue(userId, out var token) || string.IsNullOrWhiteSpace(token))
            throw new ReceiptSourceException(SourceFailure.MissingToken);

        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Content = JsonContent.Create(payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new ReceiptSourceException(GetFailure(response.StatusCode));

            var body = await response.Content.ReadFromJsonAsync<T>(ct);
            return body ?? throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (JsonException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (HttpRequestException)
        {
            throw new ReceiptSourceException(SourceFailure.Unavailable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReceiptSourceException(SourceFailure.Timeout);
        }
    }

    private static SourceFailure GetFailure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => SourceFailure.Unauthorized,
        HttpStatusCode.Forbidden => SourceFailure.Forbidden,
        HttpStatusCode.TooManyRequests => SourceFailure.RateLimited,
        HttpStatusCode.RequestTimeout => SourceFailure.Timeout,
        _ => SourceFailure.Unavailable
    };

    public void Dispose() => http.Dispose();
}
