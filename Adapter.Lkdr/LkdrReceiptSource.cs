using System.Globalization;
using System.Net.Http.Headers;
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
        var payload = new
        {
            Limit = GetRecentReceipts.MaxCount,
            Offset = 0,
            DateFrom = (string?)null,
            DateTo = (string?)null,
            OrderBy = "CREATED_DATE:DESC",
            Inn = (string?)null,
            KktOwner = (string?)null
        };

        var body = await PostAsync<ReceiptListDto>(userId, "v1/receipt", payload, ct);
        return body.Receipts is null
            ? throw new ReceiptSourceException("Некорректный ответ ФНС.")
            : body.Receipts.Select(MapReceipt).ToArray();
    }
    
    public async Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct)
    {
        var response = await PostAsync<FiscalDataDto>(userId, "v1/receipt/fiscal_data", new { Key = key }, ct);
        if (response.Items is null || response.Items.Any(item => string.IsNullOrWhiteSpace(item.Name)))
            throw new ReceiptSourceException("Invalid Response");

        FiscalId fiscalId;
        try
        {
            fiscalId = ParseFiscalId(response.FiscalDriveNumber, response.FiscalDocumentNumber);
        }
        catch (FormatException)
        {
            throw new ReceiptSourceException("Invalid Response");
        }
        catch (ArgumentException)
        {
            throw new ReceiptSourceException("Invalid Response");
        }

        var operation = response.OperationType switch
        {
            1 => ReceiptOperation.Sale,
            2 => ReceiptOperation.Return,
            null => ReceiptOperation.Unknown,
            _ => ReceiptOperation.Other
        };
        var merchant = string.IsNullOrWhiteSpace(response.RetailPlace) ? response.User : response.RetailPlace;
        return new ReceiptDetails(ParseDate(response.DateTime), merchant?.Trim() ?? "", new Money(response.TotalSum),
            operation, response.Items.Select(item => new ReceiptItem(
                item.Name.Trim(), item.Quantity, new Money(item.Price), new Money(item.Sum), item.PaymentType)).ToArray())
        {
            FiscalId = fiscalId
        };
    }

    private static FiscalId? TryParseFiscalId(string? driveNumber, long? documentNumber)
    {
        if (string.IsNullOrWhiteSpace(driveNumber) || documentNumber is null)
            return null;
        return new FiscalId(driveNumber, documentNumber.Value);
    }

    private static FiscalId ParseFiscalId(string? driveNumber, long? documentNumber) =>
        TryParseFiscalId(driveNumber, documentNumber)
        ?? throw new FormatException("fiscal id is missing.");
    
    private static DateTime ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.DateTime
            : throw new ReceiptSourceException("Invalid Response");

    private static ReceiptSummary MapReceipt(ReceiptDto? row)
    {
        if (row is null || string.IsNullOrWhiteSpace(row.Key) ||
            !DateTimeOffset.TryParse(row.CreatedDate, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var date))
            throw new ReceiptSourceException("Некорректный ответ ФНС.");

        var merchant = string.IsNullOrWhiteSpace(row.KktOwner) ? "Магазин не указан" : row.KktOwner.Trim();
        return new ReceiptSummary(row.Key, date.DateTime, merchant, new Money(row.TotalSum));
    }
    
    private async Task<T> PostAsync<T>(long userId, string path, object payload, CancellationToken ct)
    {
        if (!tokens.TryGetValue(userId, out var token) || string.IsNullOrWhiteSpace(token))
            throw new ReceiptSourceException("Для этого Telegram ID отсутствует токен ФНС.");

        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Content = JsonContent.Create(payload, options: Json);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new ReceiptSourceException($"ФНС вернула HTTP {(int)response.StatusCode}.");

            var body = await response.Content.ReadFromJsonAsync<T>(Json, ct);
            return body ?? throw new ReceiptSourceException("Некорректный ответ ФНС.");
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

    public void Dispose() => http.Dispose();

    private sealed class ReceiptListDto
    {
        public ReceiptDto?[]? Receipts { get; init; }
    }

    private sealed class ReceiptDto
    {
        public required string Key { get; init; }
        public string? CreatedDate { get; init; }
        public string? FiscalDriveNumber { get; init; }
        public long FiscalDocumentNumber { get; init; }
        public string? KktOwner { get; init; }
        public decimal TotalSum { get; init; }
    }

    private sealed class FiscalDataDto
    {
        public required string DateTime { get; init; }
        public string? FiscalDriveNumber { get; init; }
        public long? FiscalDocumentNumber { get; init; }
        public string? User { get; init; }
        public string? RetailPlace { get; init; }
        public required decimal TotalSum { get; init; }
        public decimal EcashTotalSum { get; init; }
        public decimal CashTotalSum { get; init; }
        public decimal PrepaidSum { get; init; }
        public int? OperationType { get; init; }
        public required ItemDto[] Items { get; init; }
    }
    
    private sealed class ItemDto
    {
        public required string Name { get; init; }
        public required decimal Quantity { get; init; }
        public required decimal Price { get; init; }
        public required decimal Sum { get; init; }
        public int? PaymentType { get; init; }
    }

}
