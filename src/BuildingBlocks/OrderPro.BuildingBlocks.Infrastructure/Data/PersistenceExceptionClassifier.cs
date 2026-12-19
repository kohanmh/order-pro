using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public static class PersistenceExceptionClassifier
{
    public static PersistenceFailureInfo Classify(Exception exception)
    {
        while (exception is RetryLimitExceededException { InnerException: { } inner })
        {
            exception = inner;
        }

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
                1205 or 1222 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920 => (PersistenceFailure.Transient, 3),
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
