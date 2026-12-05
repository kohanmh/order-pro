using System.Data.Common;
using Dapper;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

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

internal static class IntelligenceProductMapper
{
    public static async Task<List<IntelligenceProductResponse>> MapAsync(
        DbConnection connection,
        IReadOnlyList<ProductAdminRow> rows,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];
        const string categorySql =
            """
            SELECT ProductId, CategoryId
            FROM [catalog].ProductCategories
            WHERE ProductId IN @Ids
            """;
        List<ProductCategoryLink> categories =
            (await connection.QueryAsync<ProductCategoryLink>(new CommandDefinition(categorySql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        const string audienceSql =
            """
            SELECT ProductId, Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId IN @Ids
            """;
        List<AudienceLink> audiences =
            (await connection.QueryAsync<AudienceLink>(new CommandDefinition(audienceSql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        return rows.Select(x => new IntelligenceProductResponse(
            x.Id,
            x.Name,
            x.Slug,
            x.Sku,
            x.Barcode,
            x.BrandId,
            x.TaxRateId,
            x.Description,
            x.Unit,
            x.MinOrderQuantity,
            x.MaxOrderQuantity,
            x.PackSize,
            x.PiecesPerCarton,
            x.BasePrice,
            x.IsActive,
            x.IsFeatured,
            x.SortOrder,
            x.OutsourceId,
            categories.Where(c => c.ProductId == x.Id).Select(c => c.CategoryId).ToArray(),
            audiences.Where(a => a.ProductId == x.Id && a.Kind == "CustomerCategory").Select(a => a.AudienceId).ToArray(),
            audiences.Where(a => a.ProductId == x.Id && a.Kind == "StoreCategory").Select(a => a.AudienceId).ToArray(),
            x.CreatedAtUtc,
            x.UpdatedAtUtc,
            Convert.ToBase64String(x.RowVersion))).ToList();
    }

    private sealed record ProductCategoryLink(Guid ProductId, Guid CategoryId);

    private sealed record AudienceLink(Guid ProductId, string Kind, Guid AudienceId);
}
