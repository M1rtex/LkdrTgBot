namespace Adapter.Lkdr;

internal class LkdrOptions
{
    public string BaseUrl { get; set; } = "";
    public int TimeoutSeconds { get; set; }
    public bool UseSystemProxy { get; set; }
    public Dictionary<string, LkdrSessionOptions> Sessions { get; set; } = new();
}

internal class LkdrSessionOptions
{
    public string AccessToken { get; set; } = "";
}
