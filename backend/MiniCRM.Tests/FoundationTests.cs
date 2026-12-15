using Microsoft.EntityFrameworkCore;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests;

public class FoundationTests
{
    [Fact]
    public void Model_and_migrations_are_in_sync()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_check").Options);
        Assert.NotEmpty(db.Database.GetMigrations());
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
