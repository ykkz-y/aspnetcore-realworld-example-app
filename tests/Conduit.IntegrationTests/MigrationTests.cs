using System.Linq;
using Conduit.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Conduit.IntegrationTests;

public class MigrationTests
{
    [Fact]
    public void Expect_Migrations_To_Match_The_Model()
    {
        // an in-memory SQLite database lives as long as its connection is open
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = new ConduitContext(
            new DbContextOptionsBuilder().UseSqlite(connection).Options
        );

        context.InitializeDatabase();

        Assert.NotEmpty(context.Database.GetAppliedMigrations());
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.False(
            context.Database.HasPendingModelChanges(),
            "The model has changed: add a migration (see docs/rules.md)"
        );
        Assert.Empty(context.Articles.ToList());
    }
}
