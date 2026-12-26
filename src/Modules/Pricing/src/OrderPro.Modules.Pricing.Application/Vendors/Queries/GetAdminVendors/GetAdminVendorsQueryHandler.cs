using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;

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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
                    OR v.Phone LIKE '%' + @Search + '%'
                )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {baseSql};",
            new { Search = term, request.IsActive },
            cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                v.Id AS {nameof(VendorListRow.Id)}, 
                v.Name AS {nameof(VendorListRow.Name)}, 
                v.Code AS {nameof(VendorListRow.Code)}, 
                v.Phone AS {nameof(VendorListRow.Phone)}, 
                v.EconomicCode AS {nameof(VendorListRow.EconomicCode)},
                v.ImagePath AS {nameof(VendorListRow.ImagePath)}, 
                v.IsActive AS {nameof(VendorListRow.IsActive)}, 
                v.RowVersion AS {nameof(VendorListRow.RowVersion)}
            {baseSql}
            ORDER BY v.[Name] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorListRow> rows = (await connection.QueryAsync<VendorListRow>(
            new CommandDefinition(dataSql, new { Search = term, request.IsActive, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken)))
            .AsList();

        List<VendorAdminListItemResponse> items =
        [
            .. rows.Select(row => new VendorAdminListItemResponse(
                row.Id,
                row.Name,
                row.Code,
                string.IsNullOrEmpty(row.Phone) ? null : row.Phone,
                string.IsNullOrEmpty(row.EconomicCode) ? null : row.EconomicCode,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
                row.IsActive,
                Convert.ToBase64String(row.RowVersion)))
        ];
        return new PaginatedResult<VendorAdminListItemResponse>(items, page, pageSize, totalCount);
    }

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
