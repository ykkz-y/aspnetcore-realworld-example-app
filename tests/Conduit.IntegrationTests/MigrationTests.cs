using System.Linq;
using Conduit.Domain;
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

    [Fact]
    public void Expect_Duplicates_To_Stop_The_Migration_Without_Losing_Data()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = new ConduitContext(
            new DbContextOptionsBuilder().UseSqlite(connection).Options
        );
        context.Database.Migrate("AddBookmarks");
        // the username index is created after the email index, so this also covers a partial failure
        context.Persons.Add(new Person { Username = "same", Email = "first@example.com" });
        context.Persons.Add(new Person { Username = "same", Email = "second@example.com" });
        context.SaveChanges();

        var ex = Assert.Throws<SqliteException>(context.InitializeDatabase);

        Assert.Contains("Persons.Username", ex.Message);
        Assert.Equal(2, context.Persons.Count());

        // the application starts again once the duplicate is resolved by hand
        context.Persons.OrderBy(x => x.PersonId).Last().Username = "renamed";
        context.SaveChanges();
        context.InitializeDatabase();

        Assert.Empty(context.Database.GetPendingMigrations());
    }
}
