using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchAdminResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchAdminResponse>>> Handle(
        GetAdminVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PricingPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [pricing].VendorBranches AS b
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR b.Name LIKE '%' + @Search + '%'
                OR b.Code LIKE '%' + @Search + '%'
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT b.Id, b.VendorId, b.Name, b.Code, b.Phone, b.Address, b.IsActive, b.RowVersion
            {baseSql}
            ORDER BY b.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<BranchRow> rows = (await connection.QueryAsync<BranchRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

        List<RestrictionRow> restrictions = [];
        if (rows.Count > 0)
        {
            restrictions = (await connection.QueryAsync<RestrictionRow>(
                """
                SELECT VendorBranchId, Kind, MethodId
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE VendorBranchId IN @Ids
                """,
                new { Ids = rows.Select(x => x.Id).ToArray() })).AsList();
        }

        var items = rows.Select(x => VendorBranchAdminMapping.ToResponse(x, restrictions)).ToList();
        return new PaginatedResult<VendorBranchAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record BranchRow(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    string Phone,
    string Address,
    bool IsActive,
    byte[] RowVersion);

internal sealed record RestrictionRow(Guid VendorBranchId, string Kind, Guid MethodId);

internal static class VendorBranchAdminMapping
{
    public static VendorBranchAdminResponse ToResponse(
        BranchRow row,
        IReadOnlyList<RestrictionRow> restrictions) =>
        new(
            row.Id,
            row.VendorId,
            row.Name,
            row.Code,
            NullIfEmpty(row.Phone),
            NullIfEmpty(row.Address),
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            Methods(restrictions, row.Id, nameof(BranchMethodKind.Payment)),
            Methods(restrictions, row.Id, nameof(BranchMethodKind.Delivery)));

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId)];

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;
}
