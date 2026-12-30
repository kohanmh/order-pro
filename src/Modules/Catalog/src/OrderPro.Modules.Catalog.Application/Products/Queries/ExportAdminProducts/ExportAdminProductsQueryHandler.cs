using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

internal sealed class ExportAdminProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricingApi)
    : IQueryHandler<ExportAdminProductsQuery, IReadOnlyList<ProductExportResponse>>
{
    public async Task<Result<IReadOnlyList<ProductExportResponse>>> Handle(
        ExportAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (!TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductExportResponse>>(ProductErrors.InvalidUnit);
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
}
