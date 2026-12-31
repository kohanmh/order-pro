using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipment;

internal sealed class CreateShipmentCommandHandler(
    IOrderCommandRepository orders,
    IRouteStopCommandRepository stops,
    IProductSubstitutionCommandRepository substitutions,
    IShipmentCommandRepository shipments,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateShipmentCommand, ShipmentResponse>
{
    public Task<Result<ShipmentResponse>> Handle(
        CreateShipmentCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            token => ExecuteAsync(request, token),
            ShipmentErrors.ConcurrencyConflict,
            ShipmentErrors.Conflict,
            cancellationToken);

    private async Task<Result<ShipmentResponse>> ExecuteAsync(
        CreateShipmentCommand request,
        CancellationToken cancellationToken)
    {
        Result itemsValid = ValidateItems(request.Items);
        if (itemsValid.IsFailure)
        {
            return Result.Failure<ShipmentResponse>(itemsValid.Error);
        }

        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "create_shipment",
            request.IdempotencyKey,
            new
            {
                Number = request.ShipmentNumber.Trim().ToUpperInvariant(),
                request.OrderId,
                request.RouteStopId,
                request.WarehouseId,
                WarehouseCode = request.WarehouseCode.Trim().ToUpperInvariant(),
                Items = request.Items.OrderBy(x => x.OrderLineId).Select(x => new
                {
                    x.OrderLineId,
                    x.SubstitutionId,
                    x.Quantity,
                    Allocations = x.Allocations.OrderBy(a => a.ReservationId)
                })
            },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<ShipmentResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await LoadAsync(evaluated.Value.ResourceId, true, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteWithinTransactionAsync(
            operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Value.Definition },
            async (claim, ct) =>
            {
                if (!await orders.ExistsAsync(request.OrderId, ct))
                {
                    return Result.Failure<ShipmentResponse>(OrderErrors.NotFound(request.OrderId));
                }

                if (request.RouteStopId.HasValue)
                {
                    RouteStop? stop = await stops.GetByIdAsync(request.RouteStopId.Value, ct);
                    if (stop is null || stop.OrderId != request.OrderId)
                    {
                        return Result.Failure<ShipmentResponse>(ShipmentErrors.RouteStopOrderMismatch);
                    }
                }

                Order? order = await orders.GetByIdAsync(request.OrderId, ct);
                if (order is null)
                {
                    return Result.Failure<ShipmentResponse>(OrderErrors.NotFound(request.OrderId));
                }

                DateTime now = clock.UtcNow;
                Result<Domain.Shipments.Shipment> created = Domain.Shipments.Shipment.Create(
                    request.ShipmentNumber,
                    request.OrderId,
                    request.RouteStopId,
                    request.WarehouseId,
                    request.WarehouseCode,
                    request.ActorId,
                    now);
                if (created.IsFailure)
                {
                    return Result.Failure<ShipmentResponse>(created.Error);
                }

                Domain.Shipments.Shipment shipment = created.Value;
                shipments.Add(shipment);
                List<ShipmentItem> items = [];
                List<ShipmentAllocation> allocations = [];

                foreach (CreateShipmentItem requested in request.Items)
                {
                    if (!order.Lines.Any(x => x.Id == requested.OrderLineId))
                    {
                        return Result.Failure<ShipmentResponse>(ShipmentErrors.LineNotFound);
                    }

                    if (requested.SubstitutionId.HasValue)
                    {
                        ProductSubstitution? substitution =
                            await substitutions.GetByIdAsync(requested.SubstitutionId.Value, ct);
                        if (substitution is null
                            || substitution.OrderLineId != requested.OrderLineId
                            || substitution.Status != SubstitutionStatus.Accepted)
                        {
                            return Result.Failure<ShipmentResponse>(ShipmentErrors.SubstitutionNotAccepted);
                        }
                    }

                    Result<ShipmentItem> item = ShipmentItem.Create(
                        shipment.Id,
                        requested.OrderLineId,
                        requested.SubstitutionId,
                        requested.Quantity);
                    if (item.IsFailure)
                    {
                        return Result.Failure<ShipmentResponse>(item.Error);
                    }

                    shipments.InsertItem(item.Value);
                    items.Add(item.Value);

                    foreach (CreateShipmentAllocation allocationRequest in requested.Allocations)
                    {
                        Result<ShipmentAllocation> allocation = ShipmentAllocation.Create(
                            item.Value.Id,
                            allocationRequest.ReservationId,
                            allocationRequest.Quantity,
                            allocationRequest.LotNumber,
                            allocationRequest.ExpiresAt,
                            allocationRequest.UnitCostMinorUnits);
                        if (allocation.IsFailure)
                        {
                            return Result.Failure<ShipmentResponse>(allocation.Error);
                        }

                        shipments.InsertAllocation(allocation.Value);
                        allocations.Add(allocation.Value);
                    }
                }

                claim(shipment.Id);
                return ShipmentMaps.Shipment(shipment, items, allocations, false);
            },
            (replayId, ct) => LoadAsync(replayId, true, ct), cancellationToken);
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

    private static Result ValidateItems(IReadOnlyList<CreateShipmentItem> items)
    {
        if (items.Count is 0 or > 500)
        {
            return Result.Failure(ShipmentErrors.ItemsRequired);
        }

        foreach (CreateShipmentItem item in items)
        {
            if (item.Quantity <= 0
                || item.Allocations.Count == 0
                || item.Allocations.Sum(x => x.Quantity) < item.Quantity)
            {
                return Result.Failure(ShipmentErrors.AllocationsInsufficient);
            }
        }

        if (items.Select(x => new { x.OrderLineId, x.SubstitutionId }).Distinct().Count() != items.Count)
        {
            return Result.Failure(ShipmentErrors.DuplicateLines);
        }

        return Result.Success();
    }
}
