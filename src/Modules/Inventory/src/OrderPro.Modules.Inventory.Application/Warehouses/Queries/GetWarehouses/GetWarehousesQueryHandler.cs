using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

internal sealed class GetWarehousesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWarehousesQuery, IReadOnlyList<WarehouseResponse>>
{
    public async Task<Result<IReadOnlyList<WarehouseResponse>>> Handle(
        GetWarehousesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT w.Id, w.Name, w.Code, w.IsActive
            FROM [inventory].Warehouses AS w
            ORDER BY w.Code;
            """;

        List<WarehouseResponse> rows = (await connection.QueryAsync<WarehouseResponse>(sql)).AsList();
        return rows;
    }
}
