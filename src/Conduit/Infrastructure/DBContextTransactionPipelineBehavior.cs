using System;
using System.Threading;
using System.Threading.Tasks;
using Mediator;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Infrastructure;

/// <summary>
/// Adds transaction to the processing pipeline
/// </summary>
/// <remarks>
/// When a concurrent request changed the same rows first, the handler runs again in a new
/// transaction. Its own checks then see the other request's rows and give the usual response
/// (409, the next free slug, or success for a repeated favorite), so handlers must not have side
/// effects outside the database.
/// </remarks>
/// <typeparam name="TRequest"></typeparam>
/// <typeparam name="TResponse"></typeparam>
public class DBContextTransactionPipelineBehavior<TRequest, TResponse>(ConduitContext context)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IMessage
{
    // one of the competing requests succeeds each time, so this only runs out under heavy contention
    private const int MaxAttempts = 10;

    public async ValueTask<TResponse> Handle(
        TRequest request,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                context.BeginTransaction();

                var result = await next(request, cancellationToken);

                context.CommitTransaction();

                return result;
            }
            catch (DbUpdateException ex) when (attempt < MaxAttempts && IsConflict(ex))
            {
                context.RollbackTransaction();
                // the entities of the failed attempt would be saved again otherwise
                context.ChangeTracker.Clear();
            }
            catch (Exception)
            {
                context.RollbackTransaction();
                throw;
            }
        }
    }

    // another request inserted the same key, or already deleted the row
    private static bool IsConflict(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException
            // SQLITE_CONSTRAINT_PRIMARYKEY and SQLITE_CONSTRAINT_UNIQUE
            is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 }
                // duplicate key in a unique index and in a constraint
                or SqlException { Number: 2601 or 2627 };
}
