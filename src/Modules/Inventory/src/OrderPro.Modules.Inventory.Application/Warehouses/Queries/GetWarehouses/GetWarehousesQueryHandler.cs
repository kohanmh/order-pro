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
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, new { Search = term });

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
            (await connection.QueryAsync<WarehouseResponseComposer.WarehouseRow>(dataSql, parameters)).AsList();

        IReadOnlyList<WarehouseResponse> items = await WarehouseResponseComposer.ComposeAsync(
            rows,
            vendorBranches,
            cancellationToken);

        return new PaginatedResult<WarehouseResponse>([.. items], page, pageSize, totalCount);
    }
}
