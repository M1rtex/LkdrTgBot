using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Models;
using Microsoft.EntityFrameworkCore;

namespace Adapter.Database;

public sealed class ReceiptDbContext(DbContextOptions<ReceiptDbContext> options) : DbContext(options)
{
    internal DbSet<ReceiptRow> Receipts => Set<ReceiptRow>();
    internal DbSet<ItemRow> Items => Set<ItemRow>();
    internal DbSet<BasketRow> Basket => Set<BasketRow>();
    internal DbSet<OutboxRow> Outbox => Set<OutboxRow>();
    internal DbSet<SyncStateRow> SyncStates => Set<SyncStateRow>();
    internal DbSet<AccountRow> Accounts => Set<AccountRow>();

    public Task<List<long>> GetActiveAccountIdsAsync(CancellationToken ct) =>
        Accounts.AsNoTracking().Where(account => account.Status == AccountStatus.Active)
            .Select(account => account.TelegramChatId).ToListAsync(ct);
    internal DbSet<SessionRow> Sessions => Set<SessionRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ReceiptRow>(receipt =>
        {
            receipt.HasIndex(row => new { row.UserId, row.LkdrKey }).IsUnique();
            receipt.HasIndex(row => new { row.UserId, row.FiscalDriveNumber, row.FiscalDocumentNumber })
                .IsUnique()
                .HasFilter("FiscalDriveNumber IS NOT NULL AND FiscalDocumentNumber IS NOT NULL");
            receipt.HasIndex(row => new { row.UserId, row.PurchasedAt });
            receipt.HasMany(row => row.Items).WithOne(row => row.Receipt)
                .HasForeignKey(row => row.ReceiptId).IsRequired();
        });

        model.Entity<ItemRow>().HasIndex(row => new { row.ReceiptId, row.ProductKey });
        model.Entity<BasketRow>().HasIndex(row => new { row.UserId, row.ProductKey }).IsUnique();
        model.Entity<OutboxRow>().HasIndex(row => new { row.UserId, row.ReceiptKey, row.Kind }).IsUnique();
        model.Entity<OutboxRow>().Property(row => row.Status).HasConversion<string>();
        model.Entity<OutboxRow>().Property(row => row.Kind).HasConversion<string>();
        model.Entity<SyncStateRow>().HasKey(row => row.UserId);
        model.Entity<AccountRow>().HasIndex(row => row.TelegramChatId).IsUnique();
        model.Entity<SessionRow>().HasKey(row => row.TelegramChatId);
    }
}

internal sealed class ReceiptRow
{
    public Guid Id { get; set; }
    public long UserId { get; set; }
    public required string LkdrKey { get; set; }
    public string? FiscalDriveNumber { get; set; }
    public long? FiscalDocumentNumber { get; set; }
    public DateTime PurchasedAt { get; set; }
    public required string Merchant { get; set; }
    public string MerchantKey { get; set; } = "";
    public decimal Total { get; set; }
    public bool HasDetails { get; set; }
    public string DetailsStatus { get; set; } = "Pending";
    public string? DetailsError { get; set; }
    public string? RawDetails { get; set; }
    public ReceiptOperation Operation { get; set; }
    public List<ItemRow> Items { get; } = [];
}

internal sealed class ItemRow
{
    public Guid Id { get; set; }
    public Guid ReceiptId { get; set; }
    public ReceiptRow Receipt { get; set; } = null!;
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string ProductKey { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public int? PaymentType { get; set; }
    public bool HasComparablePrice { get; set; }
}

internal sealed class BasketRow
{
    public Guid Id { get; set; }
    public long UserId { get; set; }
    public required string ProductKey { get; set; }
    public required string Name { get; set; }
    public decimal Quantity { get; set; }
}
