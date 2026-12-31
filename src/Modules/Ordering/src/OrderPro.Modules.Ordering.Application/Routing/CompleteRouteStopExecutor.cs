using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class CompleteRouteStopExecutor
{
    public static Task<Result<RouteStopResponse>> ExecuteAsync(
        IDeliveryRouteCommandRepository routes,
        IRouteStopCommandRepository stops,
        IBusinessIdempotency<OrderingWriteModule> operations,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        Guid routeId,
        Guid stopId,
        string? action,
        string? proofSignatureObjectKey,
        string? proofPhotoObjectKey,
        decimal? latitude,
        decimal? longitude,
        string? failureReason,
        string? rowVersion,
        string? idempotencyKey,
        string? recipientName,
        string? recipientPhone,
        CancellationToken cancellationToken)
    {
        string normalized = (action ?? string.Empty).Trim().ToLowerInvariant();
        return unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                Result<string> key = RoutingOperationGuard.NormalizeKey(idempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    routeId,
                    stopId,
                    action = normalized,
                    proofSignatureObjectKey,
                    proofPhotoObjectKey,
                    latitude,
                    longitude,
                    failureReason,
                    recipientName,
                    recipientPhone
                });
                string operation = "stop_" + normalized;
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    operation,
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<RouteStopResponse>(decision.Error);
                }

                RouteStop? stop = await stops.GetOnRouteAsync(routeId, stopId, token);
                if (stop is null)
                {
                    return Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(stopId));
                }

                if (decision.ShouldReplay)
                {
                    return RoutingMaps.Stop(stop);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        DeliveryRoute? route = await routes.GetByIdAsync(routeId, ct);
                        if (route is null)
                        {
                            return Result.Failure<RouteStopResponse>(RoutingErrors.RouteNotFound(routeId));
                        }

                        if (route.Status != DeliveryRouteStatus.Dispatched)
                        {
                            return Result.Failure<RouteStopResponse>(RoutingErrors.RouteNotDispatched);
                        }

                        Result version = RowVersionParser.EnsureMatch(stop.RowVersion, rowVersion);
                        if (version.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(version.Error);
                        }

                        DateTime now = clock.UtcNow;
                        Result completed = normalized switch
                        {
                            "deliver" => stop.Deliver(
                                proofSignatureObjectKey,
                                proofPhotoObjectKey,
                                latitude,
                                longitude,
                                now,
                                recipientName,
                                recipientPhone),
                            "fail" => stop.Fail(failureReason ?? string.Empty, now),
                            _ => Result.Failure(RoutingErrors.InvalidStopAction)
                        };
                        if (completed.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(completed.Error);
                        }

                        claim(stop.Id);
                        return RoutingMaps.Stop(stop);
                    },
                    (replayId, ct) => Task.FromResult<Result<RouteStopResponse>>(RoutingMaps.Stop(stop)), token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
    }
}
