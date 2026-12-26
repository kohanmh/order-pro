using OrderPro.Modules.Customers.Domain.Customers;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

internal sealed class GetIntelligenceCustomersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceCustomersQuery, IReadOnlyList<IntelligenceCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCustomerResponse>>> Handle(
        GetIntelligenceCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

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
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.Code) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Name) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY c.Name;
            """;

        List<IntelligenceCustomerResponse> items =
            (await connection.QueryAsync<IntelligenceCustomerResponse>(
                new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();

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
