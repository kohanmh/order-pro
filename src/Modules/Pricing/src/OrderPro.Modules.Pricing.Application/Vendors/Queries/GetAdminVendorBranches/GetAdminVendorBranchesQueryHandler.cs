using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchAdminListItemResponse>>> Handle(
        GetAdminVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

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

internal sealed record BranchRow(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    string Phone,
    string Address,
    bool IsActive,
    byte[] RowVersion,
    string? VendorName);

internal sealed record RestrictionRow(Guid VendorBranchId, string Kind, Guid MethodId);

internal static class VendorBranchAdminMapping
{
    public static VendorBranchAdminResponse ToResponse(
        BranchRow row,
        IReadOnlyList<RestrictionRow> restrictions,
        IReadOnlyDictionary<Guid, string> paymentNames,
        IReadOnlyDictionary<Guid, string> deliveryNames) =>
        new(
            row.Id,
            new VendorBranchAdminNamedRef(row.VendorId, row.VendorName ?? string.Empty),
            row.Name,
            row.Code,
            NullIfEmpty(row.Phone),
            NullIfEmpty(row.Address),
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Payment)), paymentNames),
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Delivery)), deliveryNames));

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId)];

    private static VendorBranchAdminMethodResponse[] Named(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new VendorBranchAdminMethodResponse(id, names.GetValueOrDefault(id, string.Empty)))];

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;
}
