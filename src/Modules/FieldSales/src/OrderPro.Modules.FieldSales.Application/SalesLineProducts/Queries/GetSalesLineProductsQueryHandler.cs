using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;

internal sealed class GetSalesLineProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogProductLookupClient catalog)
    : IQueryHandler<GetSalesLineProductsQuery, IReadOnlyList<SalesLineProductResponse>>
{
    public async Task<Result<IReadOnlyList<SalesLineProductResponse>>> Handle(
        GetSalesLineProductsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (500) p.SalesLineId, p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE (@SalesLineId IS NULL OR p.SalesLineId = @SalesLineId)
              AND (
                    @VendorBranchId IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM [pricing].VendorProducts AS vp
                        WHERE vp.ProductId = p.ProductId
                          AND vp.VendorBranchId = @VendorBranchId
                          AND vp.IsActive = 1
                    )
                  )
            ORDER BY p.SalesLineId, p.ProductId;
            """;

        List<SalesLineProductRow> rows = (await connection.QueryAsync<SalesLineProductRow>(new CommandDefinition(
            sql,
            new { request.SalesLineId, request.VendorBranchId }, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0)
        {
            return Array.Empty<SalesLineProductResponse>();
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await catalog.GetByIdsAsync(
            [.. rows.Select(row => row.ProductId)],
            request.AccessToken,
            cancellationToken);

        return rows
            .GroupBy(row => row.SalesLineId)
            .Select(group => new SalesLineProductResponse(
                group.Key,
                group.Select(row => ToProduct(row.ProductId, products)).ToList()))
            .ToList();
    }

    private static SalesLineProductItemResponse ToProduct(
        Guid productId,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products)
    {
        if (products.TryGetValue(productId, out CatalogProductLookupItem? item))
        {
            return new SalesLineProductItemResponse(item.Id, item.Name, item.Sku);
        }

        return new SalesLineProductItemResponse(productId, string.Empty, string.Empty);
    }

    private sealed record SalesLineProductRow(Guid SalesLineId, Guid ProductId);
}
