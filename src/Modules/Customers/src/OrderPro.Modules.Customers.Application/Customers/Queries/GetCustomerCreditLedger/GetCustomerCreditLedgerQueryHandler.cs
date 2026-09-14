using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

internal sealed class GetCustomerCreditLedgerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCustomerCreditLedgerQuery, IReadOnlyList<CustomerCreditLedgerResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerCreditLedgerResponse>>> Handle(
        GetCustomerCreditLedgerQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string existsSql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [customers].Customers WHERE Id = @CustomerId) THEN 1 ELSE 0 END;";
        bool exists = await connection.ExecuteScalarAsync<bool>(existsSql, new { request.CustomerId });
        if (!exists)
        {
            return Result.Failure<IReadOnlyList<CustomerCreditLedgerResponse>>(CustomerErrors.NotFound(request.CustomerId));
        }

        const string sql =
            """
            SELECT TOP (500)
                Id,
                CustomerId,
                ChangeType,
                Amount,
                BalanceBefore,
                BalanceAfter,
                IdempotencyKey,
                OrderId,
                Description,
                CreatedByUserId,
                CreatedAtUtc
            FROM [customers].CustomerCreditLedgers
            WHERE CustomerId = @CustomerId
            ORDER BY CreatedAtUtc DESC;
            """;

        List<CustomerCreditLedgerResponse> items =
            (await connection.QueryAsync<CustomerCreditLedgerResponse>(sql, new { request.CustomerId })).AsList();

        return items;
    }
}
