using Application.Models;

namespace Application.Interfaces;

public interface IBasketRepository
{
    Task<IReadOnlyList<BasketItem>> ListAsync(long userId, CancellationToken ct);
    Task<bool> AddAsync(long userId, PriceRecord product, CancellationToken ct);
    Task<bool> SetQuantityAsync(long userId, Guid id, decimal quantity, CancellationToken ct);
    Task<bool> RemoveAsync(long userId, Guid id, CancellationToken ct);
}