using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Maintenance;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

internal sealed class GetProductsWithoutCategoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProductsWithoutCategoryQuery, ProductCategoryAuditResponse>
{
    public async Task<Result<ProductCategoryAuditResponse>> Handle(
        GetProductsWithoutCategoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT p.Id
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND NOT EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                )
            ORDER BY p.Id;
            """;

        Guid[] ids = (await connection.QueryAsync<Guid>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList().ToArray();
        return new ProductCategoryAuditResponse(
            ids.Length,
            ids.Take(100).ToArray(),
            CatalogMaintenanceSnapshot.Compute(ids),
            Applied: false);
    }
}
