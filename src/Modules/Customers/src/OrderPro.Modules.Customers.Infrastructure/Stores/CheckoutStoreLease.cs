using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal static class CheckoutStoreLease
{
    public static async Task<Result<T>> ExecuteAsync<T>(
        string connectionString, Guid customerId, Guid storeId,
        Func<CancellationToken, Task<Result<T>>> action, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        bool executingCheckout = false;
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using System.Data.Common.DbTransaction transaction =
                await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            const string sql = """
                SELECT [IsActive] FROM [customers].[Stores] WITH (HOLDLOCK, ROWLOCK)
                WHERE [Id] = @storeId AND [CustomerId] = @customerId;
                """;
            bool active = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                sql, new { storeId, customerId }, transaction, commandTimeout: 10, cancellationToken: cancellationToken));

            executingCheckout = active;
            return active
                ? await action(cancellationToken)
                : Result.Failure<T>(Error.Conflict("Stores.Inactive", "این فروشگاه برای سفارش جدید فعال نیست."));
        }
        catch (SqlException) when (!executingCheckout)
        {
            return Result.Failure<T>(
                Error.Conflict("Stores.CheckoutUnavailable", "امکان بررسی وضعیت فروشگاه وجود ندارد. دوباره تلاش کنید."));
        }
    }
}
