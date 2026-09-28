using System.Data.Common;
using Dapper;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record ProductAdminRow(
    Guid Id,
    string Name,
    string Slug,
    string Sku,
    string Barcode,
    Guid? BrandId,
    Guid? TaxRateId,
    string Description,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    string? OutsourceId,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion);

internal static class ProductAdminComposer
{
    public static async Task<List<ProductAdminResponse>> ComposeAsync(
        DbConnection connection,
        IReadOnlyList<ProductAdminRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];

        const string categorySql =
            """
            SELECT [ProductId], [CategoryId]
            FROM [catalog].ProductCategories
            WHERE [ProductId] IN @Ids
            """;

        List<ProductCategoryLinkRow> categoryRows =
            (await connection.QueryAsync<ProductCategoryLinkRow>(categorySql, new { Ids = ids })).AsList();

        const string audienceSql =
            """
            SELECT [ProductId], [Kind], [AudienceId]
            FROM [catalog].ProductAudienceRestrictions
            WHERE [ProductId] IN @Ids
            """;

        List<ProductAudienceLinkRow> audienceRows =
            (await connection.QueryAsync<ProductAudienceLinkRow>(audienceSql, new { Ids = ids })).AsList();

        var categories = categoryRows
            .GroupBy(x => x.ProductId)
            .ToDictionary(x => x.Key, x => x.Select(y => y.CategoryId).OrderBy(y => y).ToList());

        var customerCategories = audienceRows
            .Where(x => x.Kind == "CustomerCategory")
            .GroupBy(x => x.ProductId)
            .ToDictionary(x => x.Key, x => x.Select(y => y.AudienceId).OrderBy(y => y).ToList());

        var storeCategories = audienceRows
            .Where(x => x.Kind == "StoreCategory")
            .GroupBy(x => x.ProductId)
            .ToDictionary(x => x.Key, x => x.Select(y => y.AudienceId).OrderBy(y => y).ToList());

        return rows.Select(row => new ProductAdminResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.Sku,
            row.Barcode ?? string.Empty,
            row.BrandId,
            row.TaxRateId,
            row.Description ?? string.Empty,
            row.Unit,
            row.MinOrderQuantity,
            row.MaxOrderQuantity,
            row.PackSize,
            row.PiecesPerCarton,
            row.BasePrice,
            row.IsActive,
            row.IsFeatured,
            row.SortOrder,
            row.OutsourceId,
            categories.GetValueOrDefault(row.Id) ?? [],
            customerCategories.GetValueOrDefault(row.Id) ?? [],
            storeCategories.GetValueOrDefault(row.Id) ?? [],
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion))).ToList();
    }

    private sealed record ProductCategoryLinkRow(Guid ProductId, Guid CategoryId);

    private sealed record ProductAudienceLinkRow(Guid ProductId, string Kind, Guid AudienceId);
}
