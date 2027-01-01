using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public sealed class ModuleWriteTransaction : IModuleWriteTransaction
{
    private readonly DbContext context;
    private readonly Guid transactionId;
    private ModuleWriteTransaction(DbContext context, Guid transactionId)
    {
        this.context = context;
        this.transactionId = transactionId;
    }

    public static ModuleWriteTransaction Capture(DbContext context)
    {
        IDbContextTransaction current = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("An active owning module transaction is required.");
        if (current.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
        {
            throw new InvalidOperationException("The atomic operation requires Serializable isolation.");
        }
        return new(context, current.TransactionId);
    }

    private DbTransaction Require(string ownerSchema)
    {
        if (context.Model.GetDefaultSchema() != ownerSchema ||
            context.Database.CurrentTransaction is not { } current ||
            current.TransactionId != transactionId ||
            current.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
        {
            throw new InvalidOperationException("The originating module transaction is not active.");
        }
        return current.GetDbTransaction();
    }

    public async Task ExecuteProcedureAsync(string ownerSchema, string targetSchema, string procedureName,
        IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(targetSchema, @"\A[A-Za-z][A-Za-z0-9_]*\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)) ||
            !System.Text.RegularExpressions.Regex.IsMatch(procedureName, @"\Ausp_[A-Za-z0-9_]+\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
        {
            throw new ArgumentException("Only a named module-owned procedure is allowed.");
        }
        DbTransaction transaction = Require(ownerSchema);
        DbConnection connection = transaction.Connection ?? throw new InvalidOperationException("The owning connection has closed.");
        await using DbCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandType = CommandType.StoredProcedure;
        // The independently validated identifiers name a stored procedure, not interpolated SQL.
#pragma warning disable CA2100, S2077
        command.CommandText = $"[{targetSchema}].[{procedureName}]";
#pragma warning restore CA2100, S2077
        foreach ((string name, object? value) in parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}