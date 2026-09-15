using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed class GetAdminVendorPricesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorPricesQuery, PaginatedResult<VendorPriceAdminResponse>>
{
    public async Task<Result<PaginatedResult<VendorPriceAdminResponse>>> Handle(
        GetAdminVendorPricesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PricingPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [pricing].VendorPrices AS p
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR CONVERT(nvarchar(50), p.Price) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.VendorProductId) LIKE '%' + @Search + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT
                p.Id, p.VendorProductId, p.CustomerId, p.StoreId, p.MinimumQuantity,
                p.Price, p.UnitCost, p.ValidFromUtc, p.ValidUntilUtc, p.IsActive,
                p.CreatedAtUtc, p.RowVersion
            {baseSql}
            ORDER BY p.ValidFromUtc DESC, p.MinimumQuantity DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorPriceRow> rows = (await connection.QueryAsync<VendorPriceRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        var items = rows.Select(VendorPriceAdminMapping.ToResponse).ToList();
        return new PaginatedResult<VendorPriceAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record VendorPriceRow(
    Guid Id,
    Guid VendorProductId,
    Guid? CustomerId,
    Guid? StoreId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool IsActive,
    DateTime CreatedAtUtc,
    byte[] RowVersion);

internal static class VendorPriceAdminMapping
{
    public static VendorPriceAdminResponse ToResponse(VendorPriceRow row) =>
        new(
            row.Id,
            row.VendorProductId,
            row.CustomerId,
            row.StoreId,
            row.MinimumQuantity,
            row.Price,
            row.UnitCost,
            row.ValidFromUtc,
            row.ValidUntilUtc,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
}
