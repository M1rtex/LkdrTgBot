using Adapter.Database;
using Microsoft.EntityFrameworkCore;

namespace Tests.Helpers;

internal static class TestDatabase
{
    public static ReceiptDbContext Open()
    {
        var options = new DbContextOptionsBuilder<ReceiptDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        var db = new ReceiptDbContext(options);
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        return db;
    }
}
