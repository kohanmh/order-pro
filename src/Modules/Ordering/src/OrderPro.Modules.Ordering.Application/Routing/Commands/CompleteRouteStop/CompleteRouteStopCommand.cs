using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteRouteStop;

public sealed record CompleteRouteStopCommand(
    Guid RouteId,
    Guid StopId,
    string Action,
    string? ProofSignatureObjectKey,
    string? ProofPhotoObjectKey,
    decimal? Latitude,
    decimal? Longitude,
    string? FailureReason,
    string RowVersion,
    string IdempotencyKey,
    string? RecipientName,
    string? RecipientPhone) : ICommand<RouteStopResponse>;
