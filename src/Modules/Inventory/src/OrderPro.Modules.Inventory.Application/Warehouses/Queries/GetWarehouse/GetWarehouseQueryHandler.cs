using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;

internal sealed class GetWarehouseQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWarehouseQuery, WarehouseResponse>
{
    public async Task<Result<WarehouseResponse>> Handle(
        GetWarehouseQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT w.Id, w.Name, w.Code, w.IsActive
            FROM [inventory].Warehouses AS w
            WHERE w.Id = @WarehouseId;
            """;

        WarehouseResponse? row = await connection.QuerySingleOrDefaultAsync<WarehouseResponse>(
            sql,
            new { request.WarehouseId });

        return row is null
            ? Result.Failure<WarehouseResponse>(WarehouseErrors.NotFound(request.WarehouseId))
            : row;
    }
}
