using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

internal sealed class GetAdminProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage,
    IPricingApi pricingApi)
    : IQueryHandler<GetAdminProductsQuery, PaginatedResult<ProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<ProductAdminResponse>>> Handle(
        GetAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string? unit = null;
        if (!string.IsNullOrWhiteSpace(request.Unit))
        {
            if (!Enum.TryParse(request.Unit.Trim(), true, out ProductUnit parsedUnit) || !Enum.IsDefined(parsedUnit))
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidUnit);
            }

            unit = parsedUnit.ToString();
        }

        string sortKey = "name";
        bool sortDescending = false;
        if (!string.IsNullOrWhiteSpace(request.SortBy))
        {
            string? resolvedKey = ResolveSortKey(request.SortBy.Trim());
            if (resolvedKey is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortField);
            }

            bool? descending = ResolveSortDescending(request.SortDirection);
            if (descending is null)
            {
                return Result.Failure<PaginatedResult<ProductAdminResponse>>(ProductErrors.InvalidSortDirection);
            }

            sortKey = resolvedKey;
            sortDescending = descending.Value;
        }

        IReadOnlyList<Guid> vendorProductIds =
            await AdminProductListSql.VendorProductIdsAsync(pricingApi, request.VendorId, cancellationToken);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        DynamicParameters parameters = await AdminProductListSql.BindAsync(
            connection,
            new AdminProductListFilter(
                request.SearchTerm,
                request.HasImage,
                request.CategoryId,
                request.CategoryIds,
                request.BrandId,
                request.TaxRateId,
                request.IsActive,
                request.Sku,
                request.Barcode,
                request.VendorId),
            unit,
            vendorProductIds,
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;

        string countSql = $"SELECT COUNT(*) FROM [catalog].Products AS p {whereSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));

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
                img.[ImagePath],
                p.[VendorID] AS {nameof(ProductAdminRow.VendorId)}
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

        parameters.Add("SortKey", sortKey);
        parameters.Add("SortDesc", sortDescending);
        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        List<ProductAdminRow> rows = (await connection.QueryAsync<ProductAdminRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(rows, storage, pricingApi, cancellationToken);

        return new PaginatedResult<ProductAdminResponse>(items, page, pageSize, totalCount);
    }

    private static string? ResolveSortKey(string sortBy) =>
        sortBy.ToUpperInvariant() switch
        {
            "NAME" => "name",
            "SKU" => "sku",
            "PRICE" => "price",
            "UNIT" => "unit",
            "PACKSIZE" => "packSize",
            "ISACTIVE" => "isActive",
            "BRAND" => "brand",
            "TAXRATE" => "taxRate",
            _ => null
        };

    private static bool? ResolveSortDescending(string? sortDirection) =>
        string.IsNullOrWhiteSpace(sortDirection)
            ? false
            : sortDirection.Trim().ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => null
            };
}
