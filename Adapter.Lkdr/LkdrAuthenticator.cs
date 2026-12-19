using System.Text.Json.Serialization;
using Application.Interfaces;
using Application.Models;

namespace Adapter.Lkdr;

public sealed class LkdrAuthenticator(HttpClient http) : ILkdrAuthenticator
{
    public Task<LkdrSession> ImportAsync(string refreshToken, string deviceId, CancellationToken ct) =>
        ExchangeAsync(refreshToken, deviceId, ct);

    public Task<LkdrSession> RefreshAsync(LkdrSession session, CancellationToken ct) =>
        ExchangeAsync(session.RefreshToken, session.DeviceId, ct);

    private async Task<LkdrSession> ExchangeAsync(string refreshToken, string deviceId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        using var response = await http.PostAsJsonAsync("v1/auth/token", new TokenRequest(refreshToken,
            new DeviceInfo(deviceId)), cancellationToken: ct);
        if ((int)response.StatusCode is >= 400 and < 500)
            throw new LkdrAuthRejectedException((int)response.StatusCode);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct)
            ?? throw new InvalidDataException("LKDR token response is empty.");
        if (string.IsNullOrWhiteSpace(payload.Token) || string.IsNullOrWhiteSpace(payload.RefreshToken))
            throw new InvalidDataException("LKDR token response is missing tokens.");
        if (payload.TokenExpireIn is null)
            throw new InvalidDataException("LKDR token response is missing expiry.");
        return new LkdrSession(deviceId, payload.RefreshToken, payload.Token, payload.TokenExpireIn.Value);
    }

    private record TokenRequest(
        [property: JsonPropertyName("refreshToken")] string RefreshToken,
        [property: JsonPropertyName("deviceInfo")] DeviceInfo DeviceInfo);

    private record DeviceInfo(
        [property: JsonPropertyName("deviceId")] string DeviceId);

    private record TokenResponse(
        [property: JsonPropertyName("token")] string? Token,
        [property: JsonPropertyName("tokenExpireIn")] DateTimeOffset? TokenExpireIn,
        [property: JsonPropertyName("refreshToken")] string? RefreshToken);
}
