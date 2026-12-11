using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Application;
using Domain;

namespace Adapter.Lkdr;

public sealed class LkdrReceiptSource(HttpClient http, IReadOnlyDictionary<long, string> tokens)
    : IReceiptSource, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ReceiptSummary>> ReadRecentAsync(long userId, CancellationToken ct)
    {
        if (!tokens.TryGetValue(userId, out var token) || string.IsNullOrWhiteSpace(token))
            throw new ReceiptSourceException("Для этого Telegram ID отсутствует токен ФНС.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/receipt")
        {
            Content = JsonContent.Create(new
            {
                Limit = GetRecentReceipts.MaxCount,
                Offset = 0,
                DateFrom = (string?)null,
                DateTo = (string?)null,
                OrderBy = "CREATED_DATE:DESC",
                Inn = (string?)null,
                KktOwner = (string?)null
            }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new ReceiptSourceException($"ФНС вернула HTTP {(int)response.StatusCode}.");

            var body = await response.Content.ReadFromJsonAsync<ReceiptListDto>(Json, ct);
            if (body?.Receipts is null)
                throw new ReceiptSourceException("Некорректный ответ ФНС.");

            return body.Receipts.Select(MapReceipt).ToArray();
        }
        catch (JsonException)
        {
            throw new ReceiptSourceException("Некорректный ответ ФНС.");
        }
        catch (HttpRequestException)
        {
            throw new ReceiptSourceException("Не удалось подключиться к ФНС.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReceiptSourceException("ФНС не ответила вовремя.");
        }
    }

    private static ReceiptSummary MapReceipt(ReceiptDto? row)
    {
        if (row is null || string.IsNullOrWhiteSpace(row.Key) ||
            !DateTimeOffset.TryParse(row.CreatedDate, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var date))
            throw new ReceiptSourceException("Некорректный ответ ФНС.");

        var merchant = string.IsNullOrWhiteSpace(row.KktOwner) ? "Магазин не указан" : row.KktOwner.Trim();
        return new ReceiptSummary(row.Key, date.DateTime, merchant, new Money(row.TotalSum));
    }

    public void Dispose() => http.Dispose();

    private sealed class ReceiptListDto
    {
        public ReceiptDto?[]? Receipts { get; init; }
    }

    private sealed class ReceiptDto
    {
        public required string Key { get; init; }
        public string? CreatedDate { get; init; }
        public string? KktOwner { get; init; }
        public required decimal TotalSum { get; init; }
    }

}
