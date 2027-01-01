using System;
using System.Collections.Generic;
using Conduit.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Conduit.IntegrationTests;

public class DatabaseConfigTests
{
    private static (string? Provider, string? ConnectionString) Resolve(
        string? provider,
        string? connectionString
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Conduit_DatabaseProvider"] = provider,
                    ["Conduit_ConnectionString"] = connectionString,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddConduitDbContext(configuration);
        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ConduitContext>().Database;

        return (database.ProviderName, database.GetConnectionString());
    }

    [Theory]
    [InlineData(null, null, "Sqlite", "Filename=realworld.db")]
    [InlineData("", "", "Sqlite", "Filename=realworld.db")]
    [InlineData("sqlite", "Filename=other.db", "Sqlite", "Filename=other.db")]
    [InlineData(" SqlServer ", "Server=db", "SqlServer", "Data Source=db")]
    public void Expect_Configured_Database(
        string? provider,
        string? connectionString,
        string expectedProvider,
        string expectedConnectionString
    )
    {
        var (actualProvider, actualConnectionString) = Resolve(provider, connectionString);

        Assert.Equal("Microsoft.EntityFrameworkCore." + expectedProvider, actualProvider);
        // SqlClient rewrites the keys and appends its own settings
        Assert.StartsWith(expectedConnectionString, actualConnectionString);
    }

    [Fact]
    public void Expect_SqlServer_Without_Connection_String_To_Fail() =>
        Assert.Throws<InvalidOperationException>(() => Resolve("sqlserver", null));
}
