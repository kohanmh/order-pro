using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;

internal sealed class SearchProductByBarcodeQueryHandler(IDbConnectionFactory dbConnectionFactory)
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

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);
        return composed[0];
    }
}
