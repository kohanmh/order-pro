using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>
/// Explicit scoped transaction for legacy multi-phase writes that cannot use the
/// single-flush EfTransactionExecutor. The owning unit of work still owns all saves.
/// </summary>
public sealed class EfOwnedWriteTransaction : IAsyncDisposable
{
    private readonly IDbContextTransaction transaction;

    private EfOwnedWriteTransaction(IDbContextTransaction transaction) => this.transaction = transaction;

    public static async Task<EfOwnedWriteTransaction?> BeginAsync<TDbContext>(
        TDbContext context, EfUnitOfWork<TDbContext> owner, TransactionIsolation isolation,
        CancellationToken cancellationToken = default) where TDbContext : DbContext
    {
        EnsureOwner(context, owner);
        if (!context.Database.IsRelational())
        {
            return null;
        }

        if (context.Database.CurrentTransaction is not null || System.Transactions.Transaction.Current is not null)
        {
            throw new InvalidOperationException("An owned write transaction cannot be nested.");
        }

        IsolationLevel level = isolation switch
        {
            TransactionIsolation.ReadCommitted => IsolationLevel.ReadCommitted,
            TransactionIsolation.RepeatableRead => IsolationLevel.RepeatableRead,
            TransactionIsolation.Serializable => IsolationLevel.Serializable,
            TransactionIsolation.Snapshot => IsolationLevel.Snapshot,
            _ => throw new ArgumentOutOfRangeException(nameof(isolation))
        };
        IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(level, cancellationToken);
        return new(transaction);
    }

    public Task CommitAsync(CancellationToken cancellationToken = default) => transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();

    // SQL Server transaction-owned application locks; module policy chooses resource,
    // acquisition ordering, timeout and interpretation of the native return code.
    public static async Task<int> AcquireExclusiveApplicationLockAsync<TDbContext>(
        TDbContext context, EfUnitOfWork<TDbContext> owner, string resourceName, int timeoutMilliseconds,
        CancellationToken cancellationToken = default) where TDbContext : DbContext
    {
        EnsureOwner(context, owner);
        IDbContextTransaction current = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("An application lock requires its owning transaction.");
        DbConnection connection = context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using DbCommand command = connection.CreateCommand();
        command.Transaction = current.GetDbTransaction();
        command.CommandText =
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = @resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = @timeout;
            SELECT @result;
            """;

        DbParameter resource = command.CreateParameter();
        resource.ParameterName = "@resource";
        resource.Value = resourceName;
        command.Parameters.Add(resource);

        DbParameter timeout = command.CreateParameter();
        timeout.ParameterName = "@timeout";
        timeout.Value = timeoutMilliseconds;
        command.Parameters.Add(timeout);

        object? code = await command.ExecuteScalarAsync(cancellationToken);
        return code is int result ? result : -999;
    }

    private static void EnsureOwner<TDbContext>(TDbContext context, EfUnitOfWork<TDbContext> owner) where TDbContext : DbContext
    {
        if (!owner.Owns(context))
        {
            throw new InvalidOperationException("The unit of work must belong to this transaction scope.");
        }
    }
}
