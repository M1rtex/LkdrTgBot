namespace Application.Models;

public record BasketComparisonLine(BasketItem Item, Money? BaseUnitPrice, Money? CurrentUnitPrice);
