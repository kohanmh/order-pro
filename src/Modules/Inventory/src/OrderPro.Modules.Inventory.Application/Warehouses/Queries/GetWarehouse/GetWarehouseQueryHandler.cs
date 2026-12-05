using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;

internal sealed class GetWarehouseQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetWarehouseQuery, WarehouseResponse>
{
    public async Task<Result<WarehouseResponse>> Handle(
        GetWarehouseQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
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
            FROM [inventory].Warehouses AS w
            WHERE w.Id = @WarehouseId;
            """;

        WarehouseResponseComposer.WarehouseRow? row =
            await connection.QuerySingleOrDefaultAsync<WarehouseResponseComposer.WarehouseRow>(new CommandDefinition(
                sql,
                new { request.WarehouseId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<WarehouseResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        IReadOnlyList<WarehouseResponse> items = await WarehouseResponseComposer.ComposeAsync(
            [row],
            vendorBranches,
            cancellationToken);

        return items[0];
    }
}
