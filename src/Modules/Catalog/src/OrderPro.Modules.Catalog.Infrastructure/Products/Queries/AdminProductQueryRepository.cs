using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class AdminProductQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IAdminProductQueryRepository
{
    public async Task<(int TotalCount, IReadOnlyList<ProductAdminRow> Items)> GetAdminProductsAsync(
        GetAdminProductsQuery request, string term, string normalized, string? unit,
        string sortKey, bool sortDescending, int page, int pageSize, CancellationToken cancellationToken)
    {
        Guid? categoryId = request.CategoryId is { } category && category != Guid.Empty ? category : null;
        Guid? brandId = request.BrandId is { } brand && brand != Guid.Empty ? brand : null;
        Guid? taxRateId = request.TaxRateId is { } taxRate && taxRate != Guid.Empty ? taxRate : null;
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            executor,
            AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;

        string countSql = $"SELECT COUNT(*) FROM [catalog].Products AS p {whereSql};";
        string dataSql =
            $"""
            SELECT
                p.[Id] AS {nameof(ProductAdminRow.Id)},
                p.[Name] AS {nameof(ProductAdminRow.Name)},
                p.[Sku] AS {nameof(ProductAdminRow.Sku)},
                p.[Barcode] AS {nameof(ProductAdminRow.Barcode)},
                p.[BrandId] AS {nameof(ProductAdminRow.BrandId)},
                b.[Name] AS {nameof(ProductAdminRow.BrandName)},
                p.[TaxRateId] AS {nameof(ProductAdminRow.TaxRateId)},
                t.[Name] AS {nameof(ProductAdminRow.TaxRateName)},
                t.[Percent] AS {nameof(ProductAdminRow.TaxRatePercent)},
                p.[Unit],
                p.[PackSize],
                p.[PiecesPerCarton],
                p.[BasePrice],
                p.[IsActive],
                p.[IsFeatured],
                p.[RowVersion],
                img.[ImagePath]
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            LEFT JOIN [catalog].TaxRates AS t ON t.Id = p.TaxRateId
            OUTER APPLY (
                SELECT TOP (1) i.[ImagePath]
                FROM [catalog].ProductImages AS i
                WHERE i.ProductId = p.Id
                  AND i.IsArchived = 0
                ORDER BY i.IsPrimary DESC, i.SortOrder ASC, i.Id ASC
            ) AS img
            {whereSql}
            ORDER BY
                CASE WHEN @SortDesc = 0 AND @SortKey = 'name' THEN p.Name END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'name' THEN p.Name END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'sku' THEN p.Sku END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'sku' THEN p.Sku END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'price' THEN p.BasePrice END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'price' THEN p.BasePrice END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'unit' THEN p.Unit END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'unit' THEN p.Unit END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'packSize' THEN p.PackSize END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'packSize' THEN p.PackSize END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'isActive' THEN p.IsActive END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'isActive' THEN p.IsActive END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'brand' THEN b.Name END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'brand' THEN b.Name END DESC,
                CASE WHEN @SortDesc = 0 AND @SortKey = 'taxRate' THEN t.[Percent] END ASC,
                CASE WHEN @SortDesc = 1 AND @SortKey = 'taxRate' THEN t.[Percent] END DESC,
                CASE WHEN @SortDesc = 0 THEN p.Id END ASC,
                CASE WHEN @SortDesc = 1 THEN p.Id END DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        DynamicParameters parameters = AdminProductListSql.Parameters(
            term,
            normalized,
            request.HasImage,
            categoryId,
            categoryIds,
            brandId,
            taxRateId,
            request.IsActive,
            unit);
        parameters.Add("SortKey", sortKey);
        parameters.Add("SortDesc", sortDescending);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        return await executor.QueryPageAsync<ProductAdminRow>(
            QueryConsistency.Eventual, "catalog.GetAdminProducts", countSql + dataSql, parameters, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductExportResponse>> ExportAdminProductsAsync(
        ExportAdminProductsQuery request, string term, string? unit, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            executor,
            AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;
        string sql =
            $"""
            SELECT
                p.[Name],
                p.[Slug],
                p.[Sku],
                p.[Barcode],
                b.[Name] AS BrandName,
                p.[Description],
                p.[Unit],
                p.[MinOrderQuantity],
                p.[MaxOrderQuantity],
                p.[PackSize],
                p.[PiecesPerCarton],
                p.[BasePrice] AS Price,
                p.[IsActive],
                p.[IsFeatured],
                p.[SortOrder]
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            {whereSql}
            ORDER BY p.Name ASC;
            """;

        DynamicParameters parameters = AdminProductListSql.Bind(request, term, unit, categoryIds);

        return await executor.QueryAsync<ProductExportResponse>(
            QueryConsistency.Eventual, "catalog.ExportAdminProducts", sql, parameters, cancellationToken);
    }

    public async Task<IReadOnlyList<GetAdminProductSelectionQueryHandler.SelectionRow>> GetAdminProductSelectionAsync(
        GetAdminProductSelectionQuery request, string term, string? unit, CancellationToken cancellationToken)
    {
        var export = new ExportAdminProductsQuery(
            request.SearchTerm,
            request.HasImage,
            request.CategoryId,
            request.BrandId,
            request.TaxRateId,
            request.IsActive,
            request.Unit,
            request.CategoryIds);
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            executor,
            AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;
        string sql =
            $"""
            SELECT p.[Id], p.[RowVersion]
            FROM [catalog].Products AS p
            {whereSql}
            ORDER BY p.Name ASC;
            """;

        return await executor.QueryAsync<GetAdminProductSelectionQueryHandler.SelectionRow>(
            QueryConsistency.Eventual, "catalog.GetAdminProductSelection", sql, AdminProductListSql.Bind(export, term, unit, categoryIds), cancellationToken);
    }

    public Task<GetAdminProductQueryHandler.DetailRow?> LoadAdminProductAsync(Guid id, CancellationToken cancellationToken)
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
                p.VendorID AS VendorId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion,
                b.Name AS BrandName,
                t.Name AS TaxRateName
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            LEFT JOIN [catalog].TaxRates AS t ON t.Id = p.TaxRateId
            WHERE p.Id = @Id;
            """;

        return executor.QuerySingleOrDefaultAsync<GetAdminProductQueryHandler.DetailRow>(
            QueryConsistency.Eventual, "catalog.AdminProduct.LoadAdminProductAsync", sql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<GetAdminProductQueryHandler.CategoryChainRow>> LoadAdminProductCategoriesAsync(Guid id, CancellationToken cancellationToken)
    {
        const string categorySql =
            """
            SELECT
                c.Id AS Id,
                c.Name AS Name,
                CASE
                    WHEN p.Id IS NULL
                        OR p.Id = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.Id
                END AS ParentId,
                p.Name AS ParentName,
                CASE
                    WHEN gp.Id IS NULL
                        OR gp.Id = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE gp.Id
                END AS GrandparentId,
                gp.Name AS GrandparentName
            FROM [catalog].ProductCategories AS pc
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
            LEFT JOIN [catalog].Categories AS p ON p.Id = c.ParentId
            LEFT JOIN [catalog].Categories AS gp ON gp.Id = p.ParentId
            WHERE pc.ProductId = @Id
            ORDER BY c.Name;
            """;

        return executor.QueryAsync<GetAdminProductQueryHandler.CategoryChainRow>(
            QueryConsistency.Eventual, "catalog.AdminProduct.LoadAdminProductCategoriesAsync", categorySql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<GetAdminProductQueryHandler.AudienceRow>> LoadAdminProductAudienceAsync(Guid id, CancellationToken cancellationToken)
    {
        const string audienceSql =
            """
            SELECT Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId = @Id;
            """;

        return executor.QueryAsync<GetAdminProductQueryHandler.AudienceRow>(
            QueryConsistency.Eventual, "catalog.AdminProduct.LoadAdminProductAudienceAsync", audienceSql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<ProductImageCardResponse>> LoadAdminProductImagesAsync(Guid id, CancellationToken cancellationToken)
    {
        const string imageSql =
            """
            SELECT [Id], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] = @Id AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC, [Id] ASC;
            """;

        return executor.QueryAsync<ProductImageCardResponse>(
            QueryConsistency.Eventual, "catalog.AdminProduct.LoadAdminProductImagesAsync", imageSql, new { Id = id }, cancellationToken);
    }

    public Task<IReadOnlyList<TaxCategoryNode>> LoadTaxCategoryChainAsync(Guid[] ids, int maxDepth, CancellationToken cancellationToken)
    {
        const string categorySql =
            """
            WITH chain AS (
                SELECT c.Id, c.Name, c.ParentId, c.TaxRateId, c.IsActive, 0 AS Level
                FROM [catalog].Categories AS c
                WHERE c.Id IN @Ids
                UNION ALL
                SELECT parent.Id, parent.Name, parent.ParentId, parent.TaxRateId, parent.IsActive, chain.Level + 1
                FROM [catalog].Categories AS parent
                INNER JOIN chain ON parent.Id = chain.ParentId
                WHERE chain.Level < @MaxDepth
            )
            SELECT DISTINCT Id, Name, ParentId, TaxRateId, IsActive
            FROM chain;
            """;

        return executor.QueryAsync<TaxCategoryNode>(QueryConsistency.Eventual, "catalog.AdminProduct.TaxCategoryChain",
            categorySql, new { Ids = ids, MaxDepth = maxDepth }, cancellationToken);
    }

    public Task<IReadOnlyList<TaxRateCandidate>> LoadAdminTaxRatesAsync(CancellationToken cancellationToken)
    {
        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1;
            """;
        return executor.QueryAsync<TaxRateCandidate>(QueryConsistency.Eventual, "catalog.AdminProduct.ActiveTaxRates",
            taxSql, null, cancellationToken);
    }
}
