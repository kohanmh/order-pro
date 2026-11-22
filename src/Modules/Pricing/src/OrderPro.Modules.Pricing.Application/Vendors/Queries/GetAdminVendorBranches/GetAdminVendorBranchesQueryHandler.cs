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
        (int page, int pageSize, string searchTerm) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        var parameters = new GetAdminVendorBranchesParameters(
            Search: searchTerm,
            VendorId: request.VendorId is Guid id && id != Guid.Empty ? id : null,
            IsActive: request.IsActive,
            Take: pageSize,
            Skip: (page - 1) * pageSize);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        IReadOnlyCollection<VendorBranchAdminListItemResponse> branches =
            await GetVendorBranchesAsync(connection, parameters);

        int totalCount = await CountVendorBranchesAsync(connection, parameters);

        return new PaginatedResult<VendorBranchAdminListItemResponse>(
            branches.ToList(),
            page,
            pageSize,
            totalCount);
    }

    private static async Task<IReadOnlyCollection<VendorBranchAdminListItemResponse>> GetVendorBranchesAsync(
        DbConnection connection,
        GetAdminVendorBranchesParameters parameters)
    {
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(VendorBranchAdminListItemRow.Id)},
                b.[VendorId] AS {nameof(VendorBranchAdminListItemRow.VendorId)},
                v.[Name] AS {nameof(VendorBranchAdminListItemRow.VendorName)},
                b.[Name] AS {nameof(VendorBranchAdminListItemRow.Name)},
                b.[Code] AS {nameof(VendorBranchAdminListItemRow.Code)},
                b.[IsActive] AS {nameof(VendorBranchAdminListItemRow.IsActive)},
                b.[RowVersion] AS {nameof(VendorBranchAdminListItemRow.RowVersion)}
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
            ORDER BY b.[Name] ASC
            OFFSET @Skip ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<VendorBranchAdminListItemRow> rows =
            (await connection.QueryAsync<VendorBranchAdminListItemRow>(sql, parameters)).AsList();

        return
        [
            .. rows.Select(row => new VendorBranchAdminListItemResponse(
                row.Id,
                new VendorBranchAdminVendorRef(row.VendorId, row.VendorName ?? string.Empty),
                row.Name,
                row.Code,
                row.IsActive,
                Convert.ToBase64String(row.RowVersion)))
        ];
    }

    private static async Task<int> CountVendorBranchesAsync(
        DbConnection connection,
        GetAdminVendorBranchesParameters parameters)
    {
        const string sql =
            """
            SELECT COUNT(*)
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
                );
            """;

        return await connection.ExecuteScalarAsync<int>(sql, parameters);
    }

    private sealed record GetAdminVendorBranchesParameters(
        string Search,
        Guid? VendorId,
        bool? IsActive,
        int Take,
        int Skip);

    private sealed record VendorBranchAdminListItemRow(
        Guid Id,
        Guid VendorId,
        string? VendorName,
        string Name,
        string Code,
        bool IsActive,
        byte[] RowVersion);
}
