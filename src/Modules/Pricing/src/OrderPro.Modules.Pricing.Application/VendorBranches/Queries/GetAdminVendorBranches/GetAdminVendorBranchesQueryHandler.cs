using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchItemResponse>>> Handle(
        GetAdminVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string searchTerm) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        var parameters = new Parameters(
            Search: searchTerm,
            VendorId: request.VendorId is Guid id && id != Guid.Empty ? id : null,
            IsActive: request.IsActive,
            Take: pageSize,
            Skip: (page - 1) * pageSize);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        IReadOnlyCollection<VendorBranchItemResponse> branches =
            await GetVendorBranchesAsync(connection, parameters);

        int totalCount = await CountVendorBranchesAsync(connection, parameters);

        return new PaginatedResult<VendorBranchItemResponse>(branches.ToList(), page, pageSize, totalCount);
    }

    private static async Task<IReadOnlyCollection<VendorBranchItemResponse>> GetVendorBranchesAsync(DbConnection connection, Parameters parameters)
    {
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(BranchRow.Id)},
                b.[Name] AS {nameof(BranchRow.Name)},
                b.[Code] AS {nameof(BranchRow.Code)},
                b.[IsActive] AS {nameof(BranchRow.IsActive)},
                b.[RowVersion] AS {nameof(BranchRow.RowVersion)},
                v.[Id] AS {nameof(VendorRef.Id)},
                v.[Name] AS {nameof(VendorRef.Name)}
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

        return (await connection.QueryAsync<BranchRow, VendorRef, VendorBranchItemResponse>(
            sql,
            (branch, vendor) => new VendorBranchItemResponse(
                branch.Id,
                vendor ?? new VendorRef(Guid.Empty, string.Empty),
                branch.Name,
                branch.Code,
                branch.IsActive,
                Convert.ToBase64String(branch.RowVersion)),
            parameters,
            splitOn: nameof(VendorRef.Id))).AsList();
    }

    private static async Task<int> CountVendorBranchesAsync(DbConnection connection, Parameters parameters)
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

    private sealed record Parameters(
        string Search,
        Guid? VendorId,
        bool? IsActive,
        int Take,
        int Skip);

    private sealed record BranchRow(
        Guid Id,
        string Name,
        string Code,
        bool IsActive,
        byte[] RowVersion);
}
