using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Conduit.IntegrationTests;

/// <summary>
/// runs requests through the whole pipeline on a migrated SQLite file, one context per request
/// </summary>
public class SqliteFixture : IDisposable
{
    public const string CurrentUser = "username";

    private readonly string _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
    private readonly RivalInterceptor _rival = new();
    private readonly ServiceProvider _provider;

    public SqliteFixture()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddConduit();
        services.AddScoped<ICurrentUserAccessor>(_ => new StubCurrentUserAccessor(CurrentUser));
        // without pooling the file is released as soon as the context is disposed
        services.AddDbContext<ConduitContext>(options =>
            options.UseSqlite($"Filename={_path};Pooling=False").AddInterceptors(_rival)
        );
        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ConduitContext>().InitializeDatabase();
    }

    public async Task<T> SendAsync<T>(IRequest<T> request)
    {
        using var scope = _provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    /// <summary>
    /// sends the request, and lets the rival commit after its checks but before its first save
    /// </summary>
    public async Task<T> SendWithRivalAsync<T>(IRequest<T> request, IRequest<T> rival)
    {
        _rival.Action = () => SendAsync(rival);
        var result = await SendAsync(request);
        Assert.Null(_rival.Action);
        return result;
    }

    public async Task<T> QueryAsync<T>(Func<ConduitContext, Task<T>> query)
    {
        using var scope = _provider.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ConduitContext>());
    }

    public void Dispose()
    {
        _provider.Dispose();
        File.Delete(_path);
        GC.SuppressFinalize(this);
    }

    // SQLite runs the transactions one after another, so the race never happens by itself.
    // Releasing the lock for a moment gives the order that READ COMMITTED allows on SQL Server.
    private sealed class RivalInterceptor : SaveChangesInterceptor
    {
        public Func<Task>? Action { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Action is { } action)
            {
                Action = null;
                var database = eventData.Context!.Database;
                await database.ExecuteSqlRawAsync("COMMIT", cancellationToken);
                await action();
                await database.ExecuteSqlRawAsync("BEGIN IMMEDIATE", cancellationToken);
            }

            return result;
        }
    }
}
