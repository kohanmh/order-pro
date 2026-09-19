using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliveryRoute;

public sealed record CreateDeliveryRouteCommand(
    string RouteNumber,
    Guid VendorBranchId,
    DateOnly ServiceDate,
    Guid DriverId,
    string VehicleNumber,
    IReadOnlyList<RouteStopRequest> Stops,
    string IdempotencyKey) : ICommand<DeliveryRouteResponse>;
