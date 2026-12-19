namespace Application.Models;

public record BasketComparison(
    IReadOnlyList<BasketComparisonLine> Lines, Money BaseTotal, Money CurrentTotal, int MatchedCount)
{
    public decimal? ChangePercent =>
        BaseTotal.Rubles > 0 ? (CurrentTotal.Rubles / BaseTotal.Rubles - 1) * 100 : null;
}