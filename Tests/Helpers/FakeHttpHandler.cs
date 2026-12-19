using System.Net;
using System.Text;
using System.Text.Json;

namespace Tests.Helpers;

internal sealed class FakeHttpHandler(HttpStatusCode status, string response) : HttpMessageHandler
{
    public string? Path { get; private set; }
    public string? Authorization { get; private set; }
    public JsonElement Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Assert.Equal(HttpMethod.Post, request.Method);
        Path = request.RequestUri!.AbsolutePath;
        Authorization = request.Headers.Authorization?.ToString();
        Body = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));

        return new HttpResponseMessage(status)
        {
            Content = new StringContent(response, Encoding.UTF8, "application/json")
        };
    }
}
