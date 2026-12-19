namespace Application.Interfaces;

public interface IAccountIdSource
{
    Task<IReadOnlyList<long>> GetActiveAccountIdsAsync(CancellationToken ct);
}
