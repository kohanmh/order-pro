using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public static class PersistenceExceptionClassifier
{
    private const int DeadlockVictimNumber = 1205;

    internal static bool IsDeadlockVictim(Exception exception) =>
        Classify(exception).ProviderErrorNumber == DeadlockVictimNumber;

    public static PersistenceFailureInfo Classify(Exception exception)
    {
        exception = Unwrap(exception);
        (PersistenceFailure Kind, int? Number) result = exception switch
        {
            OperationCanceledException => (PersistenceFailure.Cancellation, null),
            DbUpdateConcurrencyException => (PersistenceFailure.Concurrency, null),
            DbUpdateException { InnerException: SqlException sql } => ClassifySql(sql),
            DbUpdateException { InnerException: OperationCanceledException } => (PersistenceFailure.Cancellation, null),
            DbUpdateException { InnerException: TimeoutException } => (PersistenceFailure.Timeout, null),
            DbUpdateException => (PersistenceFailure.Unexpected, null),
            SqlException sql => ClassifySql(sql),
            _ => (PersistenceFailure.NotApplicable, null)
        };

        return new PersistenceFailureInfo(result.Kind, result.Number, exception.GetType().Name);
    }

    internal static CommandWriteException? IdentifyCommandWriteFailure(Exception exception)
    {
        Exception cause = Unwrap(exception);
        if (cause is DbUpdateConcurrencyException)
        {
            return new CommandWriteException(exception);
        }

        if (cause is not DbUpdateException { InnerException: SqlException sql }
            || ClassifySql(sql).Kind != PersistenceFailure.UniqueConstraint)
        {
            return null;
        }

        foreach (SqlError error in sql.Errors)
        {
            // Read only the leading diagnostic. The duplicate value can contain arbitrary text.
            string message = error.Message;
            if (error.Number == 2601
                && TryReadName(ref message, "Cannot insert duplicate key row in object '", "' with unique index '", out string table)
                && TryReadName(ref message, "", "'.", out string index))
            {
                return new CommandWriteException(exception, index, table);
            }

            if (error.Number == 2627
                && TryReadName(ref message, "Violation of PRIMARY KEY constraint '", "'. Cannot insert duplicate key in object '", out string key)
                && TryReadName(ref message, "", "'.", out string target))
            {
                return new CommandWriteException(exception, key, target);
            }
        }

        return null;
    }

    private static bool TryReadName(ref string message, string prefix, string suffix, out string name)
    {
        name = string.Empty;
        if (!message.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        int end = message.IndexOf('\'', prefix.Length);
        if (end <= prefix.Length || !message.AsSpan(end).StartsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        name = message[prefix.Length..end];
        message = message[(end + suffix.Length)..];
        return true;
    }

    private static Exception Unwrap(Exception exception)
    {
        while (exception.InnerException is { } inner
            && (exception is CommandWriteException or RetryLimitExceededException
                // SQL Server's non-retrying EF strategy wraps recognized provider failures.
                || exception is InvalidOperationException { Source: "Microsoft.EntityFrameworkCore.SqlServer" }
                    && inner is DbUpdateException or SqlException))
        {
            exception = inner;
        }

        return exception;
    }

    private static (PersistenceFailure Kind, int Number) ClassifySql(SqlException exception)
    {
        // SQL Server uses 547 for both foreign key and check constraint failures.
        // Prefer timeout, then transient, then general constraint, then uniqueness.
        // For equal priorities, keep the first number returned by the provider.
        (PersistenceFailure Kind, int Number, int Priority) selected =
            (PersistenceFailure.Unexpected, exception.Number, 0);

        foreach (SqlError error in exception.Errors)
        {
            (PersistenceFailure kind, int priority) = error.Number switch
            {
                -2 => (PersistenceFailure.Timeout, 4),
                DeadlockVictimNumber or 1222 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920 => (PersistenceFailure.Transient, 3),
                547 => (PersistenceFailure.Constraint, 2),
                2601 or 2627 => (PersistenceFailure.UniqueConstraint, 1),
                _ => (PersistenceFailure.Unexpected, 0)
            };

            if (priority > selected.Priority)
            {
                selected = (kind, error.Number, priority);
            }
        }

        return (selected.Kind, selected.Number);
    }
}
