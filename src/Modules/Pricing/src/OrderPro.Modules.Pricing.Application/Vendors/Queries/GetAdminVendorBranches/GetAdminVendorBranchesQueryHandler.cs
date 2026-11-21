using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchAdminListItemResponse>>> Handle(
        GetAdminVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? vendorId = request.VendorId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE
                (@VendorId IS NULL OR b.VendorId = @VendorId)
                AND (@IsActive IS NULL OR b.IsActive = @IsActive)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR b.Name LIKE '%' + @Search + '%'
                    OR b.Code LIKE '%' + @Search + '%'
                    OR v.Name LIKE '%' + @Search + '%'
                )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, VendorId = vendorId, request.IsActive });

        string dataSql =
            $"""
            SELECT
                b.[Id],
                b.[VendorId],
                v.[Name] AS VendorName,
                b.[Name],
                b.[Code],
                b.[IsActive],
                b.[RowVersion]
            {baseSql}
            ORDER BY b.[Name] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<ListItemRow> rows = (await connection.QueryAsync<ListItemRow>(
            dataSql,
            new
            {
                Search = term,
                VendorId = vendorId,
                request.IsActive,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        List<VendorBranchAdminListItemResponse> items =
        [
            .. rows.Select(row => new VendorBranchAdminListItemResponse(
                row.Id,
                new VendorBranchAdminNamedRef(row.VendorId, row.VendorName ?? string.Empty),
                row.Name,
                row.Code,
                row.IsActive,
                Convert.ToBase64String(row.RowVersion)))
        ];
        return new PaginatedResult<VendorBranchAdminListItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record ListItemRow(
        Guid Id,
        Guid VendorId,
        string? VendorName,
        string Name,
        string Code,
        bool IsActive,
        byte[] RowVersion);
}
