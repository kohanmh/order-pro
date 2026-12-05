using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

internal sealed class GetAdminStoreVendorBranchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingClient pricingClient)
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
                    @Search IS NULL OR @Search = N''
                    OR s.Name LIKE N'%' + @Search + N'%'
                    OR s.Code LIKE N'%' + @Search + N'%'
                    OR c.Name LIKE N'%' + @Search + N'%')
            """;

        var filter = new
        {
            Search = term,
            request.StoreId,
            request.VendorId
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
