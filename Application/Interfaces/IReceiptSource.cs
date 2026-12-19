using Application.Models;

namespace Application.Interfaces;

public interface IReceiptSource
{
    Task<ReceiptPage> ReadPageAsync(long userId, int offset, CancellationToken ct);
    Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct);
}
