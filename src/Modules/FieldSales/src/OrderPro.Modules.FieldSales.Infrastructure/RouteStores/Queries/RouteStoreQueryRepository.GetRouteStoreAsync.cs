using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;
using OrderPro.Modules.FieldSales.Application.RouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteStores.Queries;

internal sealed partial class RouteStoreQueryRepository
{
    public async Task<RouteStoreDetailRow?> GetRouteStoreAsync(GetRouteStoreQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.Sequence,
                s.IsActive,
                s.StoreIsActive,
                s.Latitude,
                s.Longitude,
                s.NfcTagUid,
                s.QrCode,
                s.RouteId,
                r.Name AS RouteName,
                s.StoreId,
                s.CustomerId
            FROM [fieldsales].RouteStores AS s
            LEFT JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            WHERE s.Id = @Id;
            """;

        RouteStoreDetailRow? row = await executor.QuerySingleOrDefaultAsync<RouteStoreDetailRow>(QueryConsistency.Strong, "fieldsales.GetRouteStore.QuerySingleOrDefaultAsync", sql,
            new { request.Id }, cancellationToken);
        return row;
    }
}
