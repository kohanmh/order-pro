using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

internal sealed class GetAdminStoreVendorBranchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient,
    IPricingApi pricingApi)
    : IQueryHandler<GetAdminStoreVendorBranchesQuery, PaginatedResult<AdminStoreVendorBranchResponse>>
{
    public async Task<Result<PaginatedResult<AdminStoreVendorBranchResponse>>> Handle(
        GetAdminStoreVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedBranchIds = [];
        Guid[] matchedVendorIds = [];
        if (search is not null)
        {
            matchedBranchIds =
            [
                .. (await pricingApi.SearchVendorBranchIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];

            matchedVendorIds =
            [
                .. (await pricingApi.GetVendorsAsync(cancellationToken))
                    .Where(vendor =>
                        vendor.Id != Guid.Empty
                        && (vendor.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || vendor.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || vendor.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)))
                    .Select(vendor => vendor.Id)
                    .Distinct()
                    .Take(200)
            ];
        }

        bool hasBranchMatch = matchedBranchIds.Length > 0;
        bool hasVendorMatch = matchedVendorIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [customers].StoreVendorBranches AS svb
            INNER JOIN [customers].Stores AS s ON s.Id = svb.StoreId
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE c.IsDeleted = 0
              AND (@StoreId IS NULL OR svb.StoreId = @StoreId)
              AND (@VendorId IS NULL OR svb.VendorId = @VendorId)
              AND (
                    @Search IS NULL
                    OR s.Name LIKE N'%' + @Search + N'%'
                    OR s.Code LIKE N'%' + @Search + N'%'
                    OR c.Name LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), svb.Id) LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND svb.VendorBranchId IN @BranchIds)
                    OR (@HasVendorMatch = 1 AND svb.VendorId IN @VendorIds))
            """;

        var filter = new
        {
            Search = search,
            request.StoreId,
            request.VendorId,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty],
            HasVendorMatch = hasVendorMatch ? 1 : 0,
            VendorIds = hasVendorMatch ? matchedVendorIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                svb.Id,
                svb.StoreId,
                s.Name AS StoreName,
                s.CustomerId,
                c.Name AS CustomerName,
                svb.VendorId,
                svb.VendorBranchId
            {baseSql}
            ORDER BY c.Name, s.Name, svb.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<StoreVendorBranchSqlRow> rows =
            (await connection.QueryAsync<StoreVendorBranchSqlRow>(new CommandDefinition(
                dataSql,
                new
                {
                    filter.Search,
                    filter.StoreId,
                    filter.VendorId,
                    filter.HasBranchMatch,
                    filter.BranchIds,
                    filter.HasVendorMatch,
                    filter.VendorIds,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookup> names = await StoreVendorBranchNameComposer.LoadAsync(
            pricingClient,
            rows.Select(item => item.VendorBranchId),
            cancellationToken);

        List<AdminStoreVendorBranchResponse> items =
        [
            .. rows.Select(item =>
            {
                (string vendorName, string vendorBranchName, string vendorBranchCode) =
                    StoreVendorBranchNameComposer.Names(names, item.VendorBranchId);
                return new AdminStoreVendorBranchResponse(
                    item.Id,
                    item.StoreId,
                    item.StoreName,
                    item.CustomerId,
                    item.CustomerName,
                    item.VendorId,
                    item.VendorBranchId,
                    vendorName,
                    vendorBranchName,
                    vendorBranchCode);
            })
        ];

        return new PaginatedResult<AdminStoreVendorBranchResponse>(items, page, pageSize, totalCount);
    }
}
