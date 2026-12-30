using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Scoped input for command repositories. Only shared persistence can access the context.</summary>
public sealed class CommandRepositoryContext<TDbContext> where TDbContext : DbContext
{
    internal CommandRepositoryContext(TDbContext context) => Context = context;

    internal TDbContext Context { get; }

    /// <summary>Acquire before any business or receipt reads in each import transaction attempt.</summary>
    public async Task AcquireImportWriteLockAsync(CancellationToken cancellationToken)
    {
        string schema = Context.Model.GetDefaultSchema() ?? throw new InvalidOperationException("Missing module schema.");
        // Different import kinds share receipt index gaps and can touch the same business rows.
        int status = await AcquireLockAsync(Context, $"OrderPro:import:{schema}", 60_000, cancellationToken);
        switch (status)
        {
            case 0 or 1:
                return;
            case -1:
                throw new TimeoutException("Timed out waiting for the module import transaction.");
            case -2:
                throw new OperationCanceledException(cancellationToken);
            default:
                throw new InvalidOperationException($"SQL Server could not acquire the import write lock ({status}).");
        }
    }

    internal static async Task<int> AcquireLockAsync(TDbContext context, string name, int timeoutMs, CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("The write lock requires the caller's transaction.");
        await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandTimeout = Math.Max(command.CommandTimeout, timeoutMs / 1000 + 5);
        command.CommandText = """
            DECLARE @status int;
            EXEC @status = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = @timeout;
            SELECT @status;
            """;
        DbParameter resource = command.CreateParameter();
        resource.ParameterName = "@resource";
        resource.DbType = DbType.String;
        resource.Size = 255;
        resource.Value = name;
        command.Parameters.Add(resource);
        DbParameter timeout = command.CreateParameter();
        timeout.ParameterName = "@timeout";
        timeout.DbType = DbType.Int32;
        timeout.Value = timeoutMs;
        command.Parameters.Add(timeout);
        return await command.ExecuteScalarAsync(cancellationToken) is int status
            ? status : throw new InvalidOperationException("Missing SQL Server write lock status.");
    }
}
