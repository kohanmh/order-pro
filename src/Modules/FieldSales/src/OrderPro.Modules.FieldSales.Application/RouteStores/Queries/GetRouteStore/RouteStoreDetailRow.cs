namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;

internal sealed partial class GetRouteStoreQueryHandler
{
    private sealed record RouteStoreDetailRow(
        Guid Id,
        int Sequence,
        bool IsActive,
        bool StoreIsActive,
        decimal? Latitude,
        decimal? Longitude,
        string? NfcTagUid,
        string? QrCode,
        Guid RouteId,
        string? RouteName,
        Guid StoreId,
        Guid CustomerId);
}
