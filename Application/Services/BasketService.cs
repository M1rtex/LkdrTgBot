using Application.Interfaces;
using Application.Models;

namespace Application.Services;

public sealed class BasketService(IBasketRepository baskets, IReceiptRepository receipts)
{
    public async Task<BasketComparison> CompareAsync(
        long userId, DateTime baseMonth, DateTime currentMonth, CancellationToken ct)
    {
        var basket = await baskets.ListAsync(userId, ct);
        var keys = basket.Select(item => item.ProductKey).ToArray();
        var basePrices = await receipts.ReadPricesAsync(userId, keys, baseMonth, baseMonth.AddMonths(1), ct);
        var currentPrices = await receipts.ReadPricesAsync(userId, keys, currentMonth, currentMonth.AddMonths(1), ct);
        return Compare(basket, basePrices, currentPrices);
    }

    private static BasketComparison Compare(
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
