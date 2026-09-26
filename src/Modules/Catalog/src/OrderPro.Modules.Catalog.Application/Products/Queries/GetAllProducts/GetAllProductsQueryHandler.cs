using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAllProducts;

internal sealed class GetAllProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAllProductsQuery, IReadOnlyList<ProductLookupResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupResponse>>> Handle(
        GetAllProductsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                p.[Id],
                p.[Name]
            FROM [catalog].Products AS p
            WHERE p.[IsActive] = 1
            ORDER BY p.[Name] ASC;
            """;

        List<ProductLookupResponse> items = (await connection.QueryAsync<ProductLookupResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .AsList();

        return items;
    }
}
