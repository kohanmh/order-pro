using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Application.Abstractions.Ordering;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderMethodLookupClient orderMethodLookup)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchAdminResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchAdminResponse>>> Handle(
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
            new { Search = term, VendorId = vendorId, IsActive = request.IsActive });

        string dataSql =
            $"""
            SELECT
                b.Id, b.VendorId, b.Name, b.Code, b.Phone, b.Address, b.IsActive, b.RowVersion,
                v.Name AS VendorName
            {baseSql}
            ORDER BY b.Name ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<BranchRow> rows = (await connection.QueryAsync<BranchRow>(
            dataSql,
            new
            {
                Search = term,
                VendorId = vendorId,
                IsActive = request.IsActive,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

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

        Guid[] paymentIds = [.. restrictions
            .Where(x => x.Kind == nameof(BranchMethodKind.Payment))
            .Select(x => x.MethodId)];
        Guid[] deliveryIds = [.. restrictions
            .Where(x => x.Kind == nameof(BranchMethodKind.Delivery))
            .Select(x => x.MethodId)];

        Task<IReadOnlyDictionary<Guid, string>> paymentNamesTask =
            orderMethodLookup.GetPaymentMethodNamesAsync(paymentIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> deliveryNamesTask =
            orderMethodLookup.GetDeliveryMethodNamesAsync(deliveryIds, cancellationToken);
        await Task.WhenAll(paymentNamesTask, deliveryNamesTask);
        IReadOnlyDictionary<Guid, string> paymentNames = await paymentNamesTask;
        IReadOnlyDictionary<Guid, string> deliveryNames = await deliveryNamesTask;

        var items = rows
            .Select(x => VendorBranchAdminMapping.ToResponse(x, restrictions, paymentNames, deliveryNames))
            .ToList();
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
