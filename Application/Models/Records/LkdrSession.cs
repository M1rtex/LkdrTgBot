namespace Application.Models;

public record LkdrSession(
    string DeviceId,
    string RefreshToken,
    string AccessToken,
    DateTimeOffset AccessExpiresAt)
{
    public override string ToString() => $"LkdrSession(DeviceId={DeviceId}, AccessToken=***, RefreshToken=***)";
}