using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

internal sealed class LookupProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<LookupProductsQuery, IReadOnlyList<ProductLookupResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupResponse>>> Handle(
        LookupProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds is null || request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupResponse>>(
                Array.Empty<ProductLookupResponse>());
        }

        Guid[] distinctIds = request.ProductIds.Distinct().ToArray();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                p.[Id]        AS Id,
                p.[Name]      AS Name,
                p.[Sku]       AS Sku,
                p.[Barcode]   AS Barcode,
                p.[BasePrice] AS BasePrice
            FROM [catalog].[Products] AS p
            WHERE p.[Id] IN @Ids;
            """;

        List<ProductLookupResponse> items = (await connection.QueryAsync<ProductLookupResponse>(
            new CommandDefinition(
                sql,
                new { Ids = distinctIds },
                cancellationToken: cancellationToken)))
            .AsList();

        return Result.Success<IReadOnlyList<ProductLookupResponse>>(items);
    }
}