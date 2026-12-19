using System.Net;
using Adapter.Lkdr;
using Application.Models;
using Tests.Helpers;

namespace Tests;

public class LkdrTests
{
    private static LkdrReceiptSource CreateSource(FakeHttpHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.invalid/api/") };
        var tokens = new Dictionary<long, string> { [1] = "first", [2] = "second" };
        return new LkdrReceiptSource(http, tokens);
    }

    [Fact]
    public async Task ReadPageUsesUserTokenAndKeepsRubles()
    {
        var handler = new FakeHttpHandler(HttpStatusCode.OK, """
            {
              "receipts": [
                {"key":"abc","createdDate":"2026-10-10T12:00:00","kktOwner":"Север","totalSum":"350.50"}
              ],
              "hasMore":true
            }
            """);
        using var source = CreateSource(handler);

        var page = await source.ReadPageAsync(2, 10, default);

        Assert.Equal("/api/v1/receipt", handler.Path);
        Assert.Equal("Bearer second", handler.Authorization);
        Assert.Equal(10, handler.Body.GetProperty("offset").GetInt32());
        Assert.Equal(10, handler.Body.GetProperty("limit").GetInt32());
        Assert.True(page.HasMore);
        var receipt = Assert.Single(page.Receipts);
        Assert.Equal("Север", receipt.Merchant);
        Assert.Equal(350.50m, receipt.Total.Rubles);
    }

    [Fact]
    public async Task ReadDetailsReturnsProductsAndFiscalId()
    {
        var handler = new FakeHttpHandler(HttpStatusCode.OK, """
            {
              "dateTime":"2026-10-10T12:00:00","user":"Север","totalSum":150,
              "fiscalDriveNumber":"00123","fiscalDocumentNumber":7,"operationType":1,
              "items":[{"name":"Яблоки","quantity":1.5,"price":100,"sum":150}]
            }
            """);
        using var source = CreateSource(handler);

        var receipt = await source.ReadDetailsAsync(1, "abc", default);

        Assert.Equal("/api/v1/receipt/fiscal_data", handler.Path);
        Assert.Equal("abc", handler.Body.GetProperty("key").GetString());
        Assert.Equal("Bearer first", handler.Authorization);
        Assert.Equal(new FiscalId("00123", 7), receipt.FiscalId);
        Assert.Equal(ReceiptOperation.Sale, receipt.Operation);
        var item = Assert.Single(receipt.Items);
        Assert.Equal("Яблоки", item.Name);
        Assert.Equal(1.5m, item.Quantity);
        Assert.Equal(150m, item.LineTotal.Rubles);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, SourceFailure.SessionExpired)]
    [InlineData(HttpStatusCode.Forbidden, SourceFailure.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests, SourceFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, SourceFailure.Unavailable)]
    [InlineData(HttpStatusCode.OK, SourceFailure.InvalidResponse)]
    public async Task FailedRequestIsNotAnEmptyList(HttpStatusCode status, SourceFailure expected)
    {
        using var source = CreateSource(new FakeHttpHandler(status, "некорректный JSON"));

        var error = await Assert.ThrowsAsync<ReceiptSourceException>(() => source.ReadPageAsync(1, 0, default));

        Assert.Equal(expected, error.Failure);
    }
}
