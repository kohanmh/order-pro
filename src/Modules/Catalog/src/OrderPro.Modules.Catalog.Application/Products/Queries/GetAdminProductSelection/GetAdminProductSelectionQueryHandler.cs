using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;

internal sealed class GetAdminProductSelectionQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricingApi)
    : IQueryHandler<GetAdminProductSelectionQuery, IReadOnlyList<ProductSelectionResponse>>
{
    public async Task<Result<IReadOnlyList<ProductSelectionResponse>>> Handle(
        GetAdminProductSelectionQuery request,
        CancellationToken cancellationToken)
    {
        if (!ExportAdminProductsQueryHandler.TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductSelectionResponse>>(ProductErrors.InvalidUnit);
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
            SELECT p.[Id], p.[RowVersion]
            FROM [catalog].Products AS p
            {whereSql}
            ORDER BY p.Name ASC;
            """;

        List<SelectionRow> rows = (await connection.QueryAsync<SelectionRow>(
            new CommandDefinition(
                sql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => new ProductSelectionResponse(row.Id, Convert.ToBase64String(row.RowVersion ?? [])))
            .ToArray();
    }

    private sealed record SelectionRow(Guid Id, byte[]? RowVersion);
}
