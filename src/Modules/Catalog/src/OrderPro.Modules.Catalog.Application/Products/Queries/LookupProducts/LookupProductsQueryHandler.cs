using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

internal sealed class LookupProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<LookupProductsQuery, IReadOnlyList<ProductLookupResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupResponse>>> Handle(
        LookupProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupResponse>>(
                Array.Empty<ProductLookupResponse>());
        }

        Guid[] distinctIds = request.ProductIds.Distinct().ToArray();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        List<ProductLookupRow> rows = (await connection.QueryAsync<ProductLookupRow>(
            new CommandDefinition(
                SearchProductsImage.LookupSql,
                new { Ids = distinctIds },
                cancellationToken: cancellationToken)))
            .AsList();

        ProductLookupResponse[] items =
        [
            .. rows.Select(row =>
            {
                string unit = row.Unit ?? string.Empty;
                return new ProductLookupResponse(
                    row.Id,
                    row.Name,
                    row.Sku,
                    row.Barcode,
                    row.BasePrice,
                    unit,
                    ProductUnitDisplay.ToFa(unit),
                    row.VendorId,
                    row.VendorName ?? string.Empty,
                    row.IsActive,
                    SearchProductsImage.ToPublicPath(storage, row.ImagePath),
                    row.BrandId,
                    row.BrandName ?? string.Empty,
                    row.PiecesPerCarton);
            })
        ];

        return Result.Success<IReadOnlyList<ProductLookupResponse>>(items);
    }

    private sealed record ProductLookupRow(
        Guid Id,
        string Name,
        string Sku,
        string Barcode,
        decimal BasePrice,
        string? Unit,
        Guid? VendorId,
        string? VendorName,
        Guid? BrandId,
        string? BrandName,
        int PiecesPerCarton,
        bool IsActive,
        string? ImagePath);
}
