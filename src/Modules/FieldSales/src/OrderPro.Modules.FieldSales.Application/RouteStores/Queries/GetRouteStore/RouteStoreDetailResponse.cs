namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;

public sealed record RouteStoreDetailResponse(
    Guid Id,
    int Sequence,
    bool IsActive,
    bool StoreIsActive,
    decimal? Latitude,
    decimal? Longitude,
    string NfcTagUid,
    string QrCode,
    RouteStoreNamedRef Route,
    RouteStoreNamedRef Store,
    RouteStoreNamedRef Customer);
