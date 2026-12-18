namespace Core.Models;

public record BasketItem(Guid Id, string ProductKey, string Name, decimal Quantity);

public record PriceRecord(
    Guid ItemId, string ProductKey, string Name, DateTime PurchasedAt,
    string Merchant, decimal Quantity, Money UnitPrice);

public record BasketComparisonLine(BasketItem Item, Money? BaseUnitPrice, Money? CurrentUnitPrice);

public record BasketComparison(
    IReadOnlyList<BasketComparisonLine> Lines, Money BaseTotal, Money CurrentTotal, int MatchedCount)
{
    public decimal? ChangePercent =>
        BaseTotal.Rubles > 0 ? (CurrentTotal.Rubles / BaseTotal.Rubles - 1) * 100 : null;
}

public static class BasketPricing
{
    public static BasketComparison Compare(
        IReadOnlyList<BasketItem> basket,
        IEnumerable<PriceRecord> basePrices,
        IEnumerable<PriceRecord> currentPrices)
    {
        var baseMedians = CalculateMedians(basePrices);
        var currentMedians = CalculateMedians(currentPrices);
        var lines = basket.Select(item => new BasketComparisonLine(
            item,
            baseMedians.TryGetValue(item.ProductKey, out var first) ? first : null,
            currentMedians.TryGetValue(item.ProductKey, out var second) ? second : null)).ToArray();

        var comparable = lines
            .Where(line => line is { BaseUnitPrice: not null, CurrentUnitPrice: not null })
            .ToArray();

        return new BasketComparison(
            lines,
            new Money(comparable.Sum(line => line.BaseUnitPrice!.Value.Rubles * line.Item.Quantity)),
            new Money(comparable.Sum(line => line.CurrentUnitPrice!.Value.Rubles * line.Item.Quantity)),
            comparable.Length);
    }

    private static Dictionary<string, Money> CalculateMedians(IEnumerable<PriceRecord> prices) =>
        prices.GroupBy(price => price.ProductKey).ToDictionary(group => group.Key, group =>
        {
            var ordered = group.Select(price => price.UnitPrice.Rubles).Order().ToArray();
            var middle = ordered.Length / 2;
            return new Money(ordered.Length % 2 == 0
                ? (ordered[middle - 1] + ordered[middle]) / 2
                : ordered[middle]);
        });
}
