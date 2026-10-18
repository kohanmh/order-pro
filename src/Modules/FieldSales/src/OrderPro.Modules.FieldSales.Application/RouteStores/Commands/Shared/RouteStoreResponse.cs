using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.Shared;

public sealed record RouteStoreResponse(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    bool IsActive,
    bool StoreIsActive,
    decimal? Latitude,
    decimal? Longitude,
    string NfcTagUid,
    string QrCode);

internal static class RouteStoreMapper
{
    internal static RouteStoreResponse Map(RouteStore store) =>
        new(
            store.Id,
            store.RouteId,
            store.StoreId,
            store.CustomerId,
            store.Sequence,
            store.IsActive,
            store.StoreIsActive,
            store.Latitude,
            store.Longitude,
            store.NfcTagUid,
            store.QrCode);
}
