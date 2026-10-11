using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

internal sealed class GetAdminProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminProductsQuery, PaginatedResult<ProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductAdminResponse>>> Handle(
        GetAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = CatalogPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        string? unit = null;
        if (!string.IsNullOrWhiteSpace(request.Unit))
        {
            if (!Enum.TryParse(request.Unit.Trim(), true, out ProductUnit parsedUnit) || !Enum.IsDefined(parsedUnit))
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidUnit);
            }

            unit = parsedUnit.ToString();
        }

        Guid? categoryId = request.CategoryId is { } category && category != Guid.Empty ? category : null;
        Guid? brandId = request.BrandId is { } brand && brand != Guid.Empty ? brand : null;
        Guid? taxRateId = request.TaxRateId is { } taxRate && taxRate != Guid.Empty ? taxRate : null;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            connection,
            AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;

        string countSql = $"SELECT COUNT(*) FROM [catalog].Products AS p {whereSql};";
        DynamicParameters countParameters = AdminProductListSql.Parameters(
            term,
            normalized,
            request.HasImage,
            categoryId,
            categoryIds,
            brandId,
            taxRateId,
            request.IsActive,
            unit);
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, countParameters);

        string dataSql =
            $"""
            SELECT
                p.[Id],
                p.[Name],
                p.[Sku],
                p.[BrandId],
                b.[Name] AS BrandName,
                p.[TaxRateId],
                t.[Name] AS TaxRateName,
                t.[Percent] AS TaxRatePercent,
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
                  AND i.IsPrimary = 1
                  AND i.IsArchived = 0
                ORDER BY i.SortOrder, i.Id
            ) AS img
            {whereSql}
            ORDER BY p.Name ASC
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
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        List<ProductAdminRow> rows = (await connection.QueryAsync<ProductAdminRow>(dataSql, parameters)).AsList();
        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(connection, rows);

        return new PaginatedResult<ProductAdminResponse>(items, page, pageSize, totalCount);
    }
}
