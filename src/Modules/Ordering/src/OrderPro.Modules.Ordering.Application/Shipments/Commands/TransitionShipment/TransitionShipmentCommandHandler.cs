using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.TransitionShipment;

internal sealed class TransitionShipmentCommandHandler(
    IOrderCommandRepository orders,
    IShipmentCommandRepository shipments,
    IOrderExceptionCommandRepository exceptions,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransitionShipmentCommand, ShipmentResponse>
{
    public Task<Result<ShipmentResponse>> Handle(
        TransitionShipmentCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            token => ExecuteAsync(request, token),
            ShipmentErrors.ConcurrencyConflict,
            ShipmentErrors.Conflict,
            cancellationToken);

    private async Task<Result<ShipmentResponse>> ExecuteAsync(
        TransitionShipmentCommand request,
        CancellationToken cancellationToken)
    {
        string action = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "shipment_" + action,
            request.IdempotencyKey,
            new
            {
                id = request.ShipmentId,
                action,
                Outcomes = request.Outcomes?.OrderBy(x => x.ShipmentItemId)
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<ShipmentResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await LoadAsync(request.ShipmentId, true, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteWithinTransactionAsync(
            operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
            async (claim, ct) =>
            {
                Domain.Shipments.Shipment? shipment = await shipments.GetByIdAsync(request.ShipmentId, ct);
                if (shipment is null)
                {
                    return Result.Failure<ShipmentResponse>(ShipmentErrors.NotFound(request.ShipmentId));
                }

                Order? order = await orders.GetByIdAsync(shipment.OrderId, ct);
                if (order is null)
                {
                    return Result.Failure<ShipmentResponse>(OrderErrors.NotFound(shipment.OrderId));
                }

                Result version = RowVersionParser.EnsureMatch(shipment.RowVersion, request.RowVersion);
                if (version.IsFailure)
                {
                    return Result.Failure<ShipmentResponse>(version.Error);
                }

                IReadOnlyList<ShipmentItem> items = await shipments.ListItemsAsync(request.ShipmentId, ct);
                IReadOnlyList<ShipmentAllocation> allocations = await shipments.ListAllocationsAsync(
                    items.Select(x => x.Id).ToArray(),
                    ct);
                DateTime now = clock.UtcNow;

                Result applied = action switch
                {
                    "pack" => shipment.Pack(
                        now,
                        items.Count > 0,
                        items.All(item => allocations.Where(a => a.ShipmentItemId == item.Id).Sum(a => a.Quantity) >= item.Quantity)),
                    "ship" => ApplyShip(shipment, order, request.ActorId, allocations, now),
                    "deliver" or "partial" => await ApplyDeliverAsync(
                        shipment,
                        order,
                        request.ActorId,
                        action,
                        items,
                        request.Outcomes,
                        now,
                        ct),
                    "cancel" => shipment.Cancel(),
                    _ => Result.Failure(ShipmentErrors.InvalidAction)
                };
                if (applied.IsFailure)
                {
                    return Result.Failure<ShipmentResponse>(applied.Error);
                }

                claim(request.ShipmentId);
                return ShipmentMaps.Shipment(shipment, items, allocations, false);
            },
            (replayId, ct) => LoadAsync(request.ShipmentId, true, ct), cancellationToken);
    }

    private static Result ApplyShip(
        Domain.Shipments.Shipment shipment,
        Order order,
        Guid actorId,
        IReadOnlyList<ShipmentAllocation> allocations,
        DateTime now)
    {
        Result shipped = shipment.Ship(now);
        if (shipped.IsFailure)
        {
            return shipped;
        }

        Result orderTransition = TransitionOrder(order, OrderStatus.Shipped, actorId, $"shipment:{shipment.Id}:ship", now);
        if (orderTransition.IsFailure)
        {
            return orderTransition;
        }

        foreach (ShipmentAllocation allocation in allocations)
        {
            allocation.Commit(now);
        }

        return Result.Success();
    }

    private async Task<Result> ApplyDeliverAsync(
        Domain.Shipments.Shipment shipment,
        Order order,
        Guid actorId,
        string action,
        IReadOnlyList<ShipmentItem> items,
        IReadOnlyList<ShipmentOutcomeInput>? outcomes,
        DateTime now,
        CancellationToken cancellationToken)
    {
        Result recorded = ApplyOutcomes(items, outcomes, now);
        if (recorded.IsFailure)
        {
            return recorded;
        }

        bool partial = items.Any(x => x.ShortQuantity > 0 || x.DamagedQuantity > 0);
        if (action == "deliver" && partial)
        {
            return Result.Failure(ShipmentErrors.HasExceptions);
        }

        Result delivered = shipment.Deliver(now, partial);
        if (delivered.IsFailure)
        {
            return delivered;
        }

        Result rolled = await RollUpOrderLinesAsync(
            order,
            items.Select(x => x.OrderLineId).Distinct().ToArray(),
            cancellationToken);
        if (rolled.IsFailure)
        {
            return rolled;
        }

        if (order.Lines.All(x => x.FulfilledQuantity == x.Quantity && x.BackorderedQuantity == 0 && x.DamagedQuantity == 0))
        {
            Result orderTransition = TransitionOrder(
                order,
                OrderStatus.Delivered,
                actorId,
                $"shipment:{shipment.Id}:deliver",
                now);
            if (orderTransition.IsFailure)
            {
                return orderTransition;
            }
        }

        return Result.Success();
    }

    private Result ApplyOutcomes(
        IReadOnlyList<ShipmentItem> items,
        IReadOnlyList<ShipmentOutcomeInput>? outcomes,
        DateTime now)
    {
        IReadOnlyList<ShipmentOutcomeInput> resolved = outcomes
            ?? items.Select(x => new ShipmentOutcomeInput(x.Id, x.Quantity, 0, 0, null)).ToArray();
        if (resolved.Count != items.Count || resolved.Select(x => x.ShipmentItemId).Distinct().Count() != items.Count)
        {
            return Result.Failure(ShipmentErrors.OutcomesRequired);
        }

        foreach (ShipmentOutcomeInput outcome in resolved)
        {
            ShipmentItem? item = items.SingleOrDefault(x => x.Id == outcome.ShipmentItemId);
            if (item is null)
            {
                return Result.Failure(ShipmentErrors.OutcomesRequired);
            }

            Result recorded = item.RecordOutcome(outcome.DeliveredQuantity, outcome.ShortQuantity, outcome.DamagedQuantity);
            if (recorded.IsFailure)
            {
                return recorded;
            }

            if (outcome.ShortQuantity > 0)
            {
                Result<OrderException> shortage = OrderException.Open(
                    item.OrderLineId,
                    OrderExceptionType.Shortage,
                    outcome.ShortQuantity,
                    outcome.ExceptionDescription ?? "Shipment shortage",
                    now);
                if (shortage.IsFailure)
                {
                    return Result.Failure(shortage.Error);
                }

                exceptions.Add(shortage.Value);
            }

            if (outcome.DamagedQuantity > 0)
            {
                Result<OrderException> damage = OrderException.Open(
                    item.OrderLineId,
                    OrderExceptionType.Damage,
                    outcome.DamagedQuantity,
                    outcome.ExceptionDescription ?? "Shipment damage",
                    now);
                if (damage.IsFailure)
                {
                    return Result.Failure(damage.Error);
                }

                exceptions.Add(damage.Value);
            }
        }

        return Result.Success();
    }

    private async Task<Result> RollUpOrderLinesAsync(
        Order order,
        IReadOnlyList<Guid> orderLineIds,
        CancellationToken cancellationToken)
    {
        foreach (Guid orderLineId in orderLineIds)
        {
            OrderLine? line = order.Lines.SingleOrDefault(x => x.Id == orderLineId);
            if (line is null)
            {
                return Result.Failure(ShipmentErrors.LineNotFound);
            }

            IReadOnlyList<ShipmentItem> outcomes = await shipments.ListItemsByOrderLineIdAsync(
                orderLineId,
                cancellationToken);

            Result<OrderLineSettlementTotals> totals = OrderLineSettlementRollup.Calculate(
                line.Quantity,
                outcomes.Where(x => x.DeliveredQuantity + x.ShortQuantity > 0)
                    .Select(x => (x.DeliveredQuantity, x.DamagedQuantity)));
            if (totals.IsFailure)
            {
                return Result.Failure(totals.Error);
            }

            Result fulfillment = line.RecordFulfillment(
                totals.Value.Delivered,
                totals.Value.Damaged,
                totals.Value.Backordered);
            if (fulfillment.IsFailure)
            {
                return fulfillment;
            }
        }

        return Result.Success();
    }

    private static Result TransitionOrder(
        Order order,
        OrderStatus next,
        Guid actorId,
        string key,
        DateTime now)
    {
        if (order.Status == next)
        {
            return Result.Success();
        }

        OrderStatus from = order.Status;
        Result transitioned = order.Transition(next);
        if (transitioned.IsFailure)
        {
            return transitioned;
        }

        order.RecordHistory(OrderStatusHistory.Create(
            order.Id,
            from,
            next,
            actorId,
            key,
            now));
        return Result.Success();
    }

    private async Task<Result<ShipmentResponse>> LoadAsync(
        Guid shipmentId,
        bool replayed,
        CancellationToken cancellationToken)
    {
        Domain.Shipments.Shipment? shipment = await shipments.GetByIdAsync(shipmentId, cancellationToken);
        if (shipment is null)
        {
            return Result.Failure<ShipmentResponse>(ShipmentErrors.NotFound(shipmentId));
        }

        IReadOnlyList<ShipmentItem> items = await shipments.ListItemsAsync(shipmentId, cancellationToken);
        IReadOnlyList<ShipmentAllocation> allocations = await shipments.ListAllocationsAsync(
            items.Select(x => x.Id).ToArray(),
            cancellationToken);
        return ShipmentMaps.Shipment(shipment, items, allocations, replayed);
    }
}
