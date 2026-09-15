using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;

internal sealed class GetProductSubstitutesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProductSubstitutesQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductSubstitutesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(request.Limit, 1, 10);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> sourceRows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id]);
        if (sourceRows.Count == 0)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.NotFound(request.Id));
        }

        ProductCardRow source = sourceRows[0];
        const string categorySql =
            """
            SELECT CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId = @Id
            """;
        Guid[] categoryIds = (await connection.QueryAsync<Guid>(categorySql, new { request.Id })).AsList().ToArray();

        bool hasCategories = categoryIds.Length > 0;
        string sql =
            $"""
            SELECT
                {CatalogProductComposer.CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1
                AND p.Id <> @Id
                AND (
                    (@BrandId IS NOT NULL AND p.BrandId = @BrandId)
                    OR (
                        @HasCategories = 1
                        AND EXISTS (
                            SELECT 1
                            FROM [catalog].ProductCategories AS pc
                            WHERE pc.ProductId = p.Id AND pc.CategoryId IN @CategoryIds
                        )
                    )
                )
            ORDER BY CASE WHEN p.BrandId = @BrandId THEN 0 ELSE 1 END, p.SortOrder ASC, p.Name ASC
            OFFSET 0 ROWS FETCH NEXT @Limit ROWS ONLY;
            """;

        var parameters = new
        {
            request.Id,
            source.BrandId,
            HasCategories = hasCategories ? 1 : 0,
            CategoryIds = hasCategories ? categoryIds : [Guid.Empty],
            Limit = limit
        };

        List<ProductCardRow> rows = (await connection.QueryAsync<ProductCardRow>(sql, parameters)).AsList();
        return (await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows)).ToArray();
    }
}
