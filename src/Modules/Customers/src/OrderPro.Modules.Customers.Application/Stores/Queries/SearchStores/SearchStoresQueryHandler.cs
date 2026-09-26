using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

internal sealed class SearchStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchStoresQuery, IReadOnlyList<SearchStoreResponse>>
{
    public async Task<Result<IReadOnlyList<SearchStoreResponse>>> Handle(
        SearchStoresQuery request,
        CancellationToken cancellationToken)
    {
        Guid? customerId = request.CustomerId is { } id && id != Guid.Empty
            ? id
            : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                s.[Id],
                s.[Name]
            FROM [customers].Stores AS s
            WHERE s.[IsActive] = 1
              AND (@CustomerId IS NULL OR s.[CustomerId] = @CustomerId)
            ORDER BY s.[Name] ASC;
            """;

        List<SearchStoreResponse> items = (await connection.QueryAsync<SearchStoreResponse>(
            new CommandDefinition(
                sql,
                new { CustomerId = customerId },
                cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
