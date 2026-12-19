using Adapter.Database;
using Adapter.Fake;
using Application.Interfaces;
using Application.Models;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Tests.Helpers;

namespace Tests;

public class SyncTests
{
    [Fact]
    public async Task SecondSyncSkipsAlreadyLoadedReceipts()
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        using var services = new ServiceCollection().AddFakeLkdrAdapter().BuildServiceProvider();
        var sync = new SyncReceipts(services.GetRequiredService<IReceiptSource>(), receipts);

        var first = await sync.RunAsync(1, default);
        var second = await sync.RunAsync(1, default);

        Assert.Equal(new SyncReport(12, 12, 0, null), first);
        Assert.Equal(new SyncReport(0, 0, 0, null), second);
        Assert.Equal(12, await receipts.CountAsync(1, default));
    }

    [Theory]
    [InlineData(SourceFailure.Unavailable)]
    [InlineData(SourceFailure.InvalidResponse)]
    public async Task NextSyncLoadsMissingDetails(SourceFailure failure)
    {
        using var db = TestDatabase.Open();
        var receipts = new ReceiptRepository(db);
        var source = new TestSource { Failure = failure };
        var sync = new SyncReceipts(source, receipts);

        var first = await sync.RunAsync(1, default);

        Assert.Equal(new SyncReport(2, 1, 1, failure), first);
        Assert.True(await receipts.HasDetailsAsync(1, "first", default));
        Assert.False(await receipts.HasDetailsAsync(1, "second", default));

        source.Failure = null;
        var retry = await sync.RunAsync(1, default);

        Assert.Equal(new SyncReport(0, 1, 0, null), retry);
        Assert.True(await receipts.HasDetailsAsync(1, "second", default));
        Assert.Equal(2, await receipts.CountAsync(1, default));
    }

    [Fact]
    public async Task DeliveredNotificationIsNotSentAgain()
    {
        using var db = TestDatabase.Open();
        var sync = new SyncReceipts(new TestSource(), new ReceiptRepository(db));
        await sync.RunAsync(1, default);
        await sync.RunAsync(1, default);

        var outbox = new OutboxStore(db);
        var now = DateTimeOffset.UtcNow;
        var messages = await outbox.ClaimAsync(10, now, default);
        Assert.Equal(2, messages.Count);
        foreach (var message in messages)
            await outbox.MarkDeliveredAsync(message.Id, now, default);

        Assert.Empty(await outbox.ClaimAsync(10, now.AddMinutes(1), default));
    }

    private sealed class TestSource : IReceiptSource
    {
        private readonly DateTime date = new(2026, 10, 1);
        public SourceFailure? Failure { get; set; }

        public Task<ReceiptPage> ReadPageAsync(long userId, int offset, CancellationToken ct)
        {
            var first = new ReceiptSummary("first", date, "Север", new Money(50));
            var second = new ReceiptSummary("second", date, "Север", new Money(50));
            return Task.FromResult(new ReceiptPage([first, second], false));
        }

        public Task<ReceiptDetails> ReadDetailsAsync(long userId, string key, CancellationToken ct)
        {
            if (key == "second" && Failure.HasValue)
                throw new ReceiptSourceException(Failure.Value);

            var bread = new ReceiptItem("Хлеб", 1, new Money(50), new Money(50), 4);
            var details = new ReceiptDetails(date, "Север", new Money(50), ReceiptOperation.Sale, [bread]);
            return Task.FromResult(details);
        }
    }
}
