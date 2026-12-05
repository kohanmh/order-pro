using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

internal sealed class GetWarehousesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetWarehousesQuery, PaginatedResult<WarehouseResponse>>
{
    public async Task<Result<PaginatedResult<WarehouseResponse>>> Handle(
        GetWarehousesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [inventory].Warehouses AS w
            WHERE (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(w.Code) LIKE N'%' + LOWER(@Search) + N'%'
            )
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new { Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                w.Id,
                w.Name,
                w.Code,
                w.IsActive,
                CASE
                    WHEN w.VendorBranchId IS NULL
                        OR w.VendorBranchId = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE w.VendorBranchId
                END AS VendorBranchId
            {baseSql}
            ORDER BY w.Code ASC, w.Id ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize };
        List<WarehouseResponseComposer.WarehouseRow> rows =
            (await connection.QueryAsync<WarehouseResponseComposer.WarehouseRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        IReadOnlyList<WarehouseResponse> items = await WarehouseResponseComposer.ComposeAsync(
            rows,
            vendorBranches,
            cancellationToken);

        return new PaginatedResult<WarehouseResponse>([.. items], page, pageSize, totalCount);
    }
}
