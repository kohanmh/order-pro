using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record ProductAdminRow(
    Guid Id,
    string Name,
    string Sku,
    Guid? BrandId,
    string? BrandName,
    Guid? TaxRateId,
    string? TaxRateName,
    decimal? TaxRatePercent,
    string Unit,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    decimal ConsumerPrice,
    bool IsActive,
    bool IsFeatured,
    byte[] RowVersion,
    string? ImagePath);

internal static class ProductAdminComposer
{
    public static async Task<List<ProductAdminResponse>> ComposeAsync(
        DbConnection connection,
        IReadOnlyList<ProductAdminRow> rows,
        IStorageProvider storage)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];

        const string categorySql =
            """
            SELECT
                pc.ProductId,
                c.Id,
                c.Name
            FROM [catalog].ProductCategories AS pc
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
            WHERE pc.ProductId IN @Ids
            ORDER BY c.Name, c.Id
            """;

        List<ProductCategoryLinkRow> categoryRows =
            (await connection.QueryAsync<ProductCategoryLinkRow>(categorySql, new { Ids = ids })).AsList();

        var categories = categoryRows
            .GroupBy(x => x.ProductId)
            .ToDictionary(
                x => x.Key,
                x => x.Select(y => new ProductAdminCategoryResponse(y.Id, y.Name)).ToList());

        Dictionary<Guid, ProductEffectiveTaxResponse> effectiveTaxes = await ProductEffectiveTaxLoader.LoadAsync(
            connection,
            [.. rows.Select(row => new ProductTaxInput(
                row.Id,
                row.TaxRateId,
                categories.TryGetValue(row.Id, out List<ProductAdminCategoryResponse>? assigned)
                    ? [.. assigned.Select(x => x.Id)]
                    : []))]);

        return rows.Select(row => new ProductAdminResponse(
            row.Id,
            row.Name,
            row.Sku,
            row.Unit,
            row.PackSize,
            row.PiecesPerCarton,
            row.BasePrice,
            row.ConsumerPrice,
            row.IsActive,
            row.IsFeatured,
            Convert.ToBase64String(row.RowVersion),
            string.IsNullOrWhiteSpace(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            categories.GetValueOrDefault(row.Id) ?? [],
            row.BrandId is Guid brandId
                ? new ProductAdminBrandResponse(brandId, row.BrandName ?? string.Empty)
                : null,
            row.TaxRateId is Guid taxRateId
                ? new ProductAdminTaxRateResponse(
                    taxRateId,
                    row.TaxRateName ?? string.Empty,
                    row.TaxRatePercent ?? 0)
                : null,
            effectiveTaxes.GetValueOrDefault(row.Id))).ToList();
    }

    private sealed record ProductCategoryLinkRow(Guid ProductId, Guid Id, string Name);
}
