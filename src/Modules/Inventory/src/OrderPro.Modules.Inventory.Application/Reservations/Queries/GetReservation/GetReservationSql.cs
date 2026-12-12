using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

internal static class GetReservationSql
{
    internal const string ById =
        $"""
        SELECT
            r.[Id] AS {nameof(ReservationRow.Id)},
            r.[StockId] AS {nameof(ReservationRow.StockId)},
            r.[OrderItemId] AS {nameof(ReservationRow.OrderItemId)},
            r.[Quantity] AS {nameof(ReservationRow.Quantity)},
            r.[Status] AS {nameof(ReservationRow.Status)},
            r.[ExpiresAtUtc] AS {nameof(ReservationRow.ExpiresAtUtc)},
            s.[ProductId] AS {nameof(ReservationRow.ProductId)},
            s.[WarehouseId] AS {nameof(ReservationRow.WarehouseId)},
            w.[Name] AS {nameof(ReservationRow.WarehouseName)}
        FROM [inventory].[StockReservations] AS r
        INNER JOIN [inventory].[Stocks] AS s ON s.[Id] = r.[StockId]
        INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = s.[WarehouseId]
        WHERE r.[Id] = @ReservationId;
        """;
}
