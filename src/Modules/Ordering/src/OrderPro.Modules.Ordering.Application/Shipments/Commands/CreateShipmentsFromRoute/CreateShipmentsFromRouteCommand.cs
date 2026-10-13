using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipmentsFromRoute;

public sealed record CreateShipmentsFromRouteLine(Guid OrderId, Guid StopId, string Outcome, string? Error);

public sealed record CreateShipmentsFromRouteResponse(
    int CreatedCount,
    int SkippedCount,
    int FailedCount,
    IReadOnlyList<CreateShipmentsFromRouteLine> Lines);

public sealed record CreateShipmentsFromRouteCommand(
    Guid ActorId,
    Guid RouteId,
    string WarehouseCode,
    Guid? WarehouseId,
    string IdempotencyKey) : ICommand<CreateShipmentsFromRouteResponse>;
