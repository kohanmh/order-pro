using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Commands.SettleDeliveryRoute;

internal sealed class SettleDeliveryRouteCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IShipmentCommandRepository shipments,
    IOrderCommandRepository orders,
    IRouteSettlementLineCommandRepository settlementLines,
    IOrderExceptionCommandRepository exceptions,
    IDriverLiabilityCommandRepository liabilities,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<SettleDeliveryRouteCommand, RouteSettlementResultResponse>
{
    public Task<Result<RouteSettlementResultResponse>> Handle(
        SettleDeliveryRouteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                if (request.ActorId == Guid.Empty)
                {
                    return Result.Failure<RouteSettlementResultResponse>(SettlementErrors.ActorRequired);
                }

                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<RouteSettlementResultResponse>(key.Error);
                }

                IReadOnlyList<RouteSettlementOutcome> outcomes = request.Outcomes ?? [];
                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    routeId = request.RouteId,
                    Outcomes = outcomes.OrderBy(x => x.ShipmentItemId)
                });
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "settle_route",
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<RouteSettlementResultResponse>(decision.Error);
                }

                DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, token);
                if (route is null)
                {
                    return Result.Failure<RouteSettlementResultResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                Result<IReadOnlyList<SettlementRow>> loaded = await SettlementRowLoader.LoadAsync(
                    stops,
                    shipments,
                    orders,
                    request.RouteId,
                    token);
                if (loaded.IsFailure)
                {
                    return Result.Failure<RouteSettlementResultResponse>(loaded.Error);
                }

                IReadOnlyList<RouteSettlementLine> saved = await settlementLines.ListByRouteAsync(
                    request.RouteId,
                    token);
                if (decision.ShouldReplay || route.Status == DeliveryRouteStatus.Completed)
                {
                    return SettlementRowLoader.ToResponse(
                        request.RouteId,
                        saved,
                        SettlementRowLoader.Plan(loaded.Value, saved.ToDictionary(x => x.ShipmentItemId)),
                        true);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        if (outcomes.Select(x => x.ShipmentItemId).Distinct().Count() != outcomes.Count
                            || outcomes.Any(x =>
                                x.ShipmentItemId == Guid.Empty
                                || x.DeliveredQuantity < 0
                                || x.CustomerDamagedQuantity < 0
                                || x.DamagedReturnQuantity < 0
                                || x.RefusedQuantity < 0))
                        {
                            return Result.Failure<RouteSettlementResultResponse>(SettlementErrors.OutcomesInvalid);
                        }

                        if (route.Status != DeliveryRouteStatus.Dispatched)
                        {
                            return Result.Failure<RouteSettlementResultResponse>(RoutingErrors.RouteNotDispatched);
                        }

                        Result version = RowVersionParser.EnsureMatch(route.RowVersion, request.RowVersion);
                        if (version.IsFailure)
                        {
                            return Result.Failure<RouteSettlementResultResponse>(version.Error);
                        }

                        SettlementRow[] shipped = loaded.Value.Where(x => x.Shipment.Status == ShipmentStatus.Shipped).ToArray();
                        var shippedIds = shipped.Select(x => x.Item.Id).ToHashSet();
                        if (outcomes.Any(x => !shippedIds.Contains(x.ShipmentItemId)))
                        {
                            return Result.Failure<RouteSettlementResultResponse>(SettlementErrors.OutcomeNotOnRoute);
                        }

                        DateTime now = clock.UtcNow;
                        var affectedLines = new HashSet<Guid>();
                        IReadOnlyList<DriverLiability> existingLiabilities = await liabilities.ListAsync(
                            route.DriverId,
                            null,
                            ct);
                        var recorded = new List<RouteSettlementLine>();
                        foreach (SettlementRow row in shipped)
                        {
                            RouteSettlementOutcome? requested = outcomes.SingleOrDefault(x => x.ShipmentItemId == row.Item.Id);
                            Result<int> fallback = RouteSettlementDefaults.Delivered(row.Item.Quantity, row.Stop.Status);
                            if (fallback.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(fallback.Error);
                            }

                            int delivered = requested?.DeliveredQuantity ?? fallback.Value;
                            int damagedAtCustomer = requested?.CustomerDamagedQuantity ?? 0;
                            Result<RouteSettlementSplit> split = RouteSettlementSplit.Create(
                                row.Item.Quantity,
                                delivered,
                                0,
                                requested?.DamagedReturnQuantity ?? 0,
                                requested?.RefusedQuantity ?? 0);
                            if (split.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(split.Error);
                            }

                            if (damagedAtCustomer > split.Value.Delivered)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(
                                    SettlementErrors.CustomerDamageExceedsDelivered);
                            }

                            Result outcome = row.Item.RecordOutcome(
                                split.Value.Delivered,
                                row.Item.Quantity - split.Value.Delivered,
                                damagedAtCustomer);
                            if (outcome.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(outcome.Error);
                            }

                            affectedLines.Add(row.Item.OrderLineId);
                            Result<RouteSettlementLine> line = RouteSettlementLine.Record(
                                request.RouteId,
                                row.Item.Id,
                                row.Item.OrderLineId,
                                row.Item.Quantity,
                                split.Value,
                                damagedAtCustomer,
                                now);
                            if (line.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(line.Error);
                            }

                            settlementLines.Add(line.Value);
                            recorded.Add(line.Value);

                            if (row.Item.ShortQuantity > 0)
                            {
                                Result<OrderException> shortage = OrderException.Open(
                                    row.Item.OrderLineId,
                                    OrderExceptionType.Shortage,
                                    row.Item.ShortQuantity,
                                    "Route settlement shortage",
                                    now);
                                if (shortage.IsFailure)
                                {
                                    return Result.Failure<RouteSettlementResultResponse>(shortage.Error);
                                }

                                exceptions.Add(shortage.Value);
                            }

                            if (damagedAtCustomer > 0)
                            {
                                Result<OrderException> damage = OrderException.Open(
                                    row.Item.OrderLineId,
                                    OrderExceptionType.Damage,
                                    damagedAtCustomer,
                                    "Customer-received damage",
                                    now);
                                if (damage.IsFailure)
                                {
                                    return Result.Failure<RouteSettlementResultResponse>(damage.Error);
                                }

                                exceptions.Add(damage.Value);
                            }

                            if (split.Value.Refused > 0
                                && !existingLiabilities.Any(x =>
                                    x.RouteId == request.RouteId
                                    && x.OrderLineId == row.Item.OrderLineId
                                    && x.Reason == DriverLiabilityReason.Missing)
                                && !recorded.Any(x => x.OrderLineId == row.Item.OrderLineId && x.RefusedQuantity > 0 && x.Id != line.Value.Id))
                            {
                                Result<DriverLiability> liability = DriverLiability.Record(
                                    route.DriverId,
                                    request.RouteId,
                                    row.Item.OrderLineId,
                                    row.Line.ProductId,
                                    split.Value.Refused,
                                    row.Line.UnitPriceMinorUnits,
                                    DriverLiabilityReason.Missing,
                                    $"Route {route.RouteNumber} — {route.ServiceDate:yyyy-MM-dd}",
                                    request.ActorId,
                                    now);
                                if (liability.IsFailure)
                                {
                                    return Result.Failure<RouteSettlementResultResponse>(liability.Error);
                                }

                                liabilities.Add(liability.Value);
                            }
                        }

                        foreach (IGrouping<Shipment, SettlementRow> group in shipped.GroupBy(x => x.Shipment))
                        {
                            bool partial = group.Any(x => x.Item.ShortQuantity > 0 || x.Item.DamagedQuantity > 0);
                            Result deliveredShipment = group.Key.Deliver(now, partial);
                            if (deliveredShipment.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(deliveredShipment.Error);
                            }
                        }

                        foreach (Guid orderLineId in affectedLines)
                        {
                            OrderLine? line = loaded.Value.Select(x => x.Line).FirstOrDefault(x => x.Id == orderLineId);
                            if (line is null)
                            {
                                continue;
                            }

                            IReadOnlyList<ShipmentItem> lineItems = await shipments.ListItemsByOrderLineIdAsync(
                                orderLineId,
                                ct);
                            Result<OrderLineSettlementTotals> totals = OrderLineSettlementRollup.Calculate(
                                line.Quantity,
                                lineItems.Select(x => (x.DeliveredQuantity, x.DamagedQuantity)));
                            if (totals.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(totals.Error);
                            }

                            Result fulfillment = line.RecordFulfillment(
                                totals.Value.Delivered,
                                totals.Value.Damaged,
                                totals.Value.Backordered);
                            if (fulfillment.IsFailure)
                            {
                                return Result.Failure<RouteSettlementResultResponse>(fulfillment.Error);
                            }
                        }

                        Result settled = route.Settle(now);
                        if (settled.IsFailure)
                        {
                            return Result.Failure<RouteSettlementResultResponse>(settled.Error);
                        }

                        claim(request.RouteId);

                        var savedMap = recorded.ToDictionary(x => x.ShipmentItemId);
                        return SettlementRowLoader.ToResponse(
                            request.RouteId,
                            recorded,
                            SettlementRowLoader.Plan(loaded.Value, savedMap),
                            false);
                    },
                    (replayId, ct) => Task.FromResult<Result<RouteSettlementResultResponse>>(SettlementRowLoader.ToResponse(
                        request.RouteId,
                        saved,
                        SettlementRowLoader.Plan(loaded.Value, saved.ToDictionary(x => x.ShipmentItemId)),
                        true)), token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
