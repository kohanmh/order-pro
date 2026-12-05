using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

internal sealed class GetIntelligenceCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceCustomersQuery, IReadOnlyList<IntelligenceCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCustomerResponse>>> Handle(
        GetIntelligenceCustomersQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT TOP (1000)
                c.Id,
                c.Code,
                c.Name,
                c.IsActive,
                (SELECT COUNT(*) FROM [customers].Stores AS s WHERE s.CustomerId = c.Id AND s.IsActive = 1) AS StoreCount
            FROM [customers].Customers AS c
            ORDER BY c.Name;
            """;

        List<IntelligenceCustomerResponse> items =
            (await connection.QueryAsync<IntelligenceCustomerResponse>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        return items;
    }
}

internal sealed class GetIntelligenceCustomerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceCustomerQuery, IntelligenceCustomerResponse>
{
    public async Task<Result<IntelligenceCustomerResponse>> Handle(
        GetIntelligenceCustomerQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                c.Id,
                c.Code,
                c.Name,
                c.IsActive,
                (SELECT COUNT(*) FROM [customers].Stores AS s WHERE s.CustomerId = c.Id AND s.IsActive = 1) AS StoreCount
            FROM [customers].Customers AS c
            WHERE c.Id = @CustomerId;
            """;

        IntelligenceCustomerResponse? item =
            await connection.QuerySingleOrDefaultAsync<IntelligenceCustomerResponse>(new CommandDefinition(sql, new { request.CustomerId }, cancellationToken: cancellationToken));

        return item is null
            ? Result.Failure<IntelligenceCustomerResponse>(CustomerErrors.NotFound(request.CustomerId))
            : item;
    }
}
