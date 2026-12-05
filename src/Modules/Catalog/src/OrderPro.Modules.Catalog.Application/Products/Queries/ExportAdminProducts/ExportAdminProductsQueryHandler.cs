using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

internal sealed class ExportAdminProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ExportAdminProductsQuery, IReadOnlyList<ProductExportResponse>>
{
    public async Task<Result<IReadOnlyList<ProductExportResponse>>> Handle(
        ExportAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (!TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductExportResponse>>(ProductErrors.InvalidUnit);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            connection,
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

        DynamicParameters parameters = Bind(request, term, unit, categoryIds);
        List<ProductExportResponse> rows = (await connection.QueryAsync<ProductExportResponse>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();

        return rows;
    }

    internal static bool TryUnit(string? raw, out string? unit)
    {
        unit = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (!Enum.TryParse(raw.Trim(), true, out ProductUnit parsed) || !Enum.IsDefined(parsed))
        {
            return false;
        }

        unit = parsed.ToString();
        return true;
    }

    internal static DynamicParameters Bind(
        ExportAdminProductsQuery request,
        string term,
        string? unit,
        Guid[]? categoryIds = null) =>
        AdminProductListSql.Parameters(
            term,
            PersianSearchNormalizer.NormalizeCollapsed(term),
            request.HasImage,
            request.CategoryId is { } category && category != Guid.Empty ? category : null,
            categoryIds ?? AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            request.BrandId is { } brand && brand != Guid.Empty ? brand : null,
            request.TaxRateId is { } taxRate && taxRate != Guid.Empty ? taxRate : null,
            request.IsActive,
            unit);
}
