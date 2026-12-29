using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed record IntelligenceProductRow(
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

internal sealed class IntelligenceProductQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IIntelligenceProductQueryRepository
{
    public async Task<IntelligenceProductResponse?> GetIntelligenceProductAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.Id,
                p.Name,
                p.Slug,
                p.Sku,
                p.Barcode,
                p.BrandId,
                p.TaxRateId,
                p.Description,
                p.Unit,
                p.MinOrderQuantity,
                p.MaxOrderQuantity,
                p.PackSize,
                p.PiecesPerCarton,
                p.BasePrice,
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            FROM [catalog].Products AS p
            WHERE p.Id = @Id;
            """;

        IntelligenceProductRow? row = await executor.QuerySingleOrDefaultAsync<IntelligenceProductRow>(
            QueryConsistency.Eventual, "catalog.GetIntelligenceProduct", sql, new { Id = id }, cancellationToken);

        return row is null ? null : (await MapAsync([row], cancellationToken)).Single();
    }

    public async Task<(int TotalCount, List<IntelligenceProductResponse> Items)> GetIntelligenceProductsAsync(
        string term, string normalized, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].Products AS p
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR p.Name LIKE '%' + @Search + '%'
                OR p.Slug LIKE '%' + @Search + '%'
                OR p.Sku LIKE '%' + @Search + '%'
                OR p.Barcode LIKE '%' + @Search + '%'
                OR p.SearchName LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
            """;

        string dataSql =
            $"""
            SELECT
                p.Id,
                p.Name,
                p.Slug,
                p.Sku,
                p.Barcode,
                p.BrandId,
                p.TaxRateId,
                p.Description,
                p.Unit,
                p.MinOrderQuantity,
                p.MaxOrderQuantity,
                p.PackSize,
                p.PiecesPerCarton,
                p.BasePrice,
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            {baseSql}
            ORDER BY p.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            Search = term,
            Normalized = normalized,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        (int totalCount, IReadOnlyList<IntelligenceProductRow> rows) = await executor.QueryPageAsync<IntelligenceProductRow>(
            QueryConsistency.Eventual, "catalog.GetIntelligenceProducts",
            $"SELECT COUNT(*) {baseSql};" + dataSql, parameters, cancellationToken);

        return (totalCount, await MapAsync(rows, cancellationToken));
    }

    private async Task<List<IntelligenceProductResponse>> MapAsync(
        IReadOnlyList<IntelligenceProductRow> rows,
        CancellationToken cancellationToken)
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
        IReadOnlyList<ProductCategoryLink> categories = await executor.QueryAsync<ProductCategoryLink>(
            QueryConsistency.Eventual, "catalog.IntelligenceProduct.categories", categorySql, new { Ids = ids }, cancellationToken);

        const string audienceSql =
            """
            SELECT ProductId, Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId IN @Ids
            """;
        IReadOnlyList<AudienceLink> audiences = await executor.QueryAsync<AudienceLink>(
            QueryConsistency.Eventual, "catalog.IntelligenceProduct.audiences", audienceSql, new { Ids = ids }, cancellationToken);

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
