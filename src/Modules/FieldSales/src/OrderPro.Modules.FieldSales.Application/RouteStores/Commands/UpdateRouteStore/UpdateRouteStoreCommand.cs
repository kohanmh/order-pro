using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.RouteStores.Commands.Shared;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.UpdateRouteStore;

public sealed record UpdateRouteStoreCommand(
    Guid RouteStoreId,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    string? QrCode,
    bool IsActive,
    bool StoreIsActive) : ICommand<RouteStoreResponse>;
