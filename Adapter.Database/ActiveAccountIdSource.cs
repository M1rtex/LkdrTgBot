using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Interfaces;

namespace Adapter.Database;

internal sealed class ActiveAccountIdSource(ReceiptDbContext db) : IAccountIdSource
{
    public async Task<IReadOnlyList<long>> GetActiveAccountIdsAsync(CancellationToken ct) => await db.GetActiveAccountIdsAsync(ct);
}