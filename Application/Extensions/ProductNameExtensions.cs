namespace Application.Extensions;

public static class ProductNameExtensions
{
    public static string NormalizeProductName(this string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();
}