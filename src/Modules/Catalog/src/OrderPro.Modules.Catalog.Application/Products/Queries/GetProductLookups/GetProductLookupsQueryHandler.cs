using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

internal sealed class GetProductLookupsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProductLookupsQuery, IReadOnlyList<ProductLookupItemResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupItemResponse>>> Handle(
        GetProductLookupsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds is null || request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupItemResponse>>([]);
        }

        Guid[] ids = [.. request.ProductIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupItemResponse>>([]);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                p.[Id] AS Id,
                p.[Name] AS Name,
                p.[Sku] AS Sku,
                p.[MinOrderQuantity] AS MinOrderQuantity,
                p.[MaxOrderQuantity] AS MaxOrderQuantity,
                p.[PackSize] AS PackSize,
                p.[PiecesPerCarton] AS PiecesPerCarton,
                p.[BasePrice] AS BasePrice,
                p.[VendorID] AS VendorId,
                p.[IsActive] AS IsActive,
                ISNULL(t.[Percent], 0) AS TaxPercent
            FROM [catalog].[Products] AS p
            LEFT JOIN [catalog].[TaxRates] AS t
                ON t.[Id] = p.[TaxRateId] AND t.[IsActive] = 1
            WHERE p.[Id] IN @Ids;
            """;

        List<ProductLookupItemResponse> rows = (await connection.QueryAsync<ProductLookupItemResponse>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        return Result.Success<IReadOnlyList<ProductLookupItemResponse>>(rows);
    }
}
