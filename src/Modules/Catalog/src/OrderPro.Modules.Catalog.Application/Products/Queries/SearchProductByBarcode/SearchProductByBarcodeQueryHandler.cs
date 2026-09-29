using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;

internal sealed class SearchProductByBarcodeQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserProductAccess productAccess)
    : IQueryHandler<SearchProductByBarcodeQuery, ProductCardResponse>
{
    public async Task<Result<ProductCardResponse>> Handle(
        SearchProductByBarcodeQuery request,
        CancellationToken cancellationToken)
    {
        string key = (request.Barcode ?? string.Empty).Trim();
        if (key.Length is 0 or > 100)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeRequired);
        }

        string sku = key.ToUpperInvariant();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        string sql =
            $"""
            SELECT
                {CatalogProductComposer.CardColumns}
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND (p.Barcode = @Key OR p.Sku = @Sku);
            """;

        List<ProductCardRow> rows =
            (await connection.QueryAsync<ProductCardRow>(sql, new { Key = key, Sku = sku })).AsList();
        if (rows.Count == 0)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
        }

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(allowed.Error);
        }

        if (allowed.Value is not null)
        {
            const string categorySql = """
                SELECT CategoryId
                FROM [catalog].ProductCategories
                WHERE ProductId = @ProductId
                """;
            List<Guid> productCategories =
                (await connection.QueryAsync<Guid>(categorySql, new { ProductId = rows[0].Id })).AsList();
            if (!UserCategoryScope.Allows(allowed.Value, productCategories))
            {
                return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
            }
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);
        return composed[0];
    }
}
