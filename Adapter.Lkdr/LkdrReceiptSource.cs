using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Interfaces;
using Application.Models;

namespace Adapter.Lkdr;

public sealed class LkdrReceiptSource(HttpClient http, IReadOnlyDictionary<long, string> tokens)
    : IReceiptSource, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private sealed class StringOrNumberConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => reader.GetDecimal().ToString(CultureInfo.InvariantCulture),
                JsonTokenType.Null => null,
                _ => throw new JsonException("Expected string or number.")
            };

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }

    private readonly SemaphoreSlim requestGate = new(1, 1);
    private long nextRequestAt = Environment.TickCount64;

    public async Task<ReceiptPage> ReadPageAsync(long userId, int offset, CancellationToken ct)
    {
        var response = await PostAsync<ReceiptListDto>(userId, "v1/receipt", new
        {
            Limit = 10,
            Offset = offset,
            DateFrom = (string?)null,
            DateTo = (string?)null,
            OrderBy = "CREATED_DATE:DESC",
            Inn = (string?)null,
            KktOwner = (string?)null
        }, ct);

        if (response.Receipts is null || response.Receipts.Any(row => string.IsNullOrWhiteSpace(row.Key)))
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        try
        {
            return new ReceiptPage(response.Receipts.Select(row =>
            {
                var fiscalId = TryParseFiscalId(row.FiscalDriveNumber, row.FiscalDocumentNumber);
                if (row.TotalSum is null)
                    throw new FormatException("LKDR totalSum is missing.");
                return new ReceiptSummary(row.Key!, ParseDate(row.CreatedDate), CleanMerchant(row.KktOwner),
                    new Money(row.TotalSum.Value))
                { FiscalId = fiscalId };
            }).ToArray(), response.HasMore, response.TotalCount);
        }
        catch (FormatException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (ArgumentException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
    }

    public async Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct)
    {
        var response = await PostAsync<FiscalDataDto>(userId, "v1/receipt/fiscal_data", new { Key = key }, ct);
        if (response.Items is null || response.Items.Any(item => string.IsNullOrWhiteSpace(item.Name)))
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);

        FiscalId fiscalId;
        try
        {
            fiscalId = ParseFiscalId(response.FiscalDriveNumber, response.FiscalDocumentNumber);
        }
        catch (FormatException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (ArgumentException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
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
            FiscalId = fiscalId,
            Payment = new PaymentDetalization(new Money(response.EcashTotalSum), new Money(response.CashTotalSum), new Money(response.PrepaidSum))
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
        ?? throw new FormatException("LKDR fiscalId is missing.");

    private async Task<T> PostAsync<T>(long userId, string path, object payload, CancellationToken ct)
    {
        if (!tokens.TryGetValue(userId, out var token) || string.IsNullOrWhiteSpace(token))
            throw new ReceiptSourceException(SourceFailure.NotConnected);

        await requestGate.WaitAsync(ct);
        try
        {
            var delay = nextRequestAt - Environment.TickCount64;
            if (delay > 0)
                await Task.Delay(TimeSpan.FromMilliseconds(delay), ct);

            nextRequestAt = Environment.TickCount64 + 1000;
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Content = JsonContent.Create(payload, options: Json);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new ReceiptSourceException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => SourceFailure.SessionExpired,
                    HttpStatusCode.Forbidden => SourceFailure.Forbidden,
                    HttpStatusCode.UnprocessableEntity => await ReadValidationFailureAsync(response, ct),
                    HttpStatusCode.TooManyRequests => SourceFailure.RateLimited,
                    HttpStatusCode.RequestTimeout => SourceFailure.Unavailable,
                    >= HttpStatusCode.InternalServerError => SourceFailure.Unavailable,
                    _ => SourceFailure.InvalidResponse
                });
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (JsonException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (NotSupportedException)
        {
            throw new ReceiptSourceException(SourceFailure.InvalidResponse);
        }
        catch (HttpRequestException)
        {
            throw new ReceiptSourceException(SourceFailure.Unavailable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReceiptSourceException(SourceFailure.Unavailable);
        }
        finally
        {
            requestGate.Release();
        }
    }

    private static async Task<SourceFailure> ReadValidationFailureAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>(Json, ct);
        return error?.Code switch
        {
            "authentication.failed.expired.token" => SourceFailure.SessionExpired,
            "authentication.failed" => SourceFailure.Forbidden,
            _ => SourceFailure.InvalidResponse
        };
    }

    // Keep the purchase's calendar date, including when LKDR includes an explicit offset.
    private static DateTime ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.DateTime
            : throw new ReceiptSourceException(SourceFailure.InvalidResponse);

    private static string CleanMerchant(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Магазин не указан" : name.Trim();

    public void Dispose()
    {
        http.Dispose();
        requestGate.Dispose();
    }

    private class ReceiptListDto(bool hasMore, ReceiptDto[] receipts, int? totalCount)
    {
        public required ReceiptDto[] Receipts { get; init; } = receipts;
        public required bool HasMore { get; init; } = hasMore;
        public int? TotalCount { get; } = totalCount;
    }

    private class ErrorDto
    {
        public string? Code { get; init; }
    }

    private class ReceiptDto(
        string? key,
        string? createdDate,
        string? fiscalDriveNumber,
        long? fiscalDocumentNumber,
        string? kktOwner,
        decimal? totalSum)
    {
        public string? Key { get; } = key;
        public string? CreatedDate { get; } = createdDate;

        [JsonConverter(typeof(StringOrNumberConverter))]
        public string? FiscalDriveNumber { get; } = fiscalDriveNumber;
        public long? FiscalDocumentNumber { get; } = fiscalDocumentNumber;
        public string? KktOwner { get; } = kktOwner;
        public decimal? TotalSum { get; } = totalSum;
    }

    private class FiscalDataDto(
        string dateTime,
        string? fiscalDriveNumber,
        long? fiscalDocumentNumber,
        string? user,
        string? retailPlace,
        decimal totalSum,
        decimal ecashTotalSum,
        decimal cashTotalSum,
        decimal prepaidSum,
        int? operationType,
        ItemDto[] items)
    {
        public required string DateTime { get; init; } = dateTime;

        [JsonConverter(typeof(StringOrNumberConverter))]
        public string? FiscalDriveNumber { get; } = fiscalDriveNumber;

        public long? FiscalDocumentNumber { get; } = fiscalDocumentNumber;
        public string? User { get; } = user;
        public string? RetailPlace { get; } = retailPlace;
        public required decimal TotalSum { get; init; } = totalSum;
        public decimal EcashTotalSum { get; } = ecashTotalSum;
        public decimal CashTotalSum { get; } = cashTotalSum;
        public decimal PrepaidSum { get; } = prepaidSum;
        public int? OperationType { get; } = operationType;
        public required ItemDto[] Items { get; init; } = items;
    }

    private class ItemDto(string name, decimal quantity, decimal price, decimal sum, int? paymentType)
    {
        public required string Name { get; init; } = name;
        public required decimal Quantity { get; init; } = quantity;
        public required decimal Price { get; init; } = price;
        public required decimal Sum { get; init; } = sum;
        public int? PaymentType { get; } = paymentType;
    }
}
