using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

internal sealed class GetAdminVendorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminVendorsQuery, PaginatedResult<VendorAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorAdminListItemResponse>>> Handle(
        GetAdminVendorsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [pricing].Vendors AS v
            WHERE
                (@IsActive IS NULL OR v.IsActive = @IsActive)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR v.Name LIKE '%' + @Search + '%'
                    OR v.Code LIKE '%' + @Search + '%'
                    OR v.EconomicCode LIKE '%' + @Search + '%'
                )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, request.IsActive });

        string dataSql =
            $"""
            SELECT
                v.Id, v.Name, v.Code, v.Phone, v.EconomicCode,
                v.ImagePath, v.IsActive, v.RowVersion
            {baseSql}
            ORDER BY v.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorListRow> rows = (await connection.QueryAsync<VendorListRow>(
            dataSql,
            new { Search = term, request.IsActive, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        List<VendorAdminListItemResponse> items =
        [
            .. rows.Select(row => new VendorAdminListItemResponse(
                row.Id,
                row.Name,
                row.Code,
                NullIfEmpty(row.Phone),
                NullIfEmpty(row.EconomicCode),
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
                row.IsActive,
                Convert.ToBase64String(row.RowVersion)))
        ];
        return new PaginatedResult<VendorAdminListItemResponse>(items, page, pageSize, totalCount);
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;

    private sealed record VendorListRow(
        Guid Id,
        string Name,
        string Code,
        string Phone,
        string EconomicCode,
        string ImagePath,
        bool IsActive,
        byte[] RowVersion);
}
