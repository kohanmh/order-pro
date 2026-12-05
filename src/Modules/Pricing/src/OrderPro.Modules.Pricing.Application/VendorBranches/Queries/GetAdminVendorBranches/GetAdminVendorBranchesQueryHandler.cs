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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        IReadOnlyList<VendorBranchListRow> rows = await GetVendorBranchesAsync(connection, parameters);
        int totalCount = await CountVendorBranchesAsync(connection, parameters, cancellationToken);

        List<VendorBranchItemResponse> items = [.. rows.Select(row => row.ToItemResponse())];
        return new PaginatedResult<VendorBranchItemResponse>(items, page, pageSize, totalCount);
    }

    private static async Task<IReadOnlyList<VendorBranchListRow>> GetVendorBranchesAsync(
        DbConnection connection,
        Parameters parameters)
    {
        const string sql =
            $"""
            SELECT
                b.[Id],
                b.[Name],
                b.[Code],
                b.[IsActive],
                b.[RowVersion],
                v.[Id] AS VendorId,
                v.[Name] AS VendorName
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

        return (await connection.QueryAsync<VendorBranchListRow, VendorJoin, VendorBranchListRow>(
            sql,
            (branch, vendor) =>
            {
                branch.Vendor = vendor;
                return branch;
            },
            parameters,
            splitOn: nameof(VendorJoin.VendorId))).AsList();
    }

    private static async Task<int> CountVendorBranchesAsync(DbConnection connection, Parameters parameters, CancellationToken cancellationToken = default)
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

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }

    private sealed record Parameters(
        string Search,
        Guid? VendorId,
        bool? IsActive,
        int Take,
        int Skip);
}

internal sealed class VendorBranchListRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public VendorJoin? Vendor { get; set; }
}

internal sealed class VendorJoin
{
    public Guid VendorId { get; init; }
    public string? VendorName { get; init; }
}

file static class VendorBranchListRowMapping
{
    public static VendorBranchItemResponse ToItemResponse(this VendorBranchListRow row) =>
        new(
            row.Id,
            row.Vendor is { VendorId: var vendorId } && vendorId != Guid.Empty
                ? new VendorRef(vendorId, row.Vendor.VendorName ?? string.Empty)
                : new VendorRef(Guid.Empty, string.Empty),
            row.Name,
            row.Code,
            row.IsActive,
            row.RowVersion is { Length: > 0 } ? Convert.ToBase64String(row.RowVersion) : string.Empty);
}
