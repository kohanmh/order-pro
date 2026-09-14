using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Routing;

public sealed class DeliveryRoute : Entity
{
    private DeliveryRoute()
    {
    }

    public Guid Id { get; private set; }
    public string RouteNumber { get; private set; } = null!;
    public Guid VendorBranchId { get; private set; }
    public DateOnly ServiceDate { get; private set; }
    public Guid DriverId { get; private set; }
    public string VehicleNumber { get; private set; } = null!;
    public DeliveryRouteStatus Status { get; private set; }
    public DateTime? DispatchedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<DeliveryRoute> Create(
        string number,
        Guid branchId,
        DateOnly date,
        Guid driverId,
        string vehicle,
        DateTime now)
    {
        if (branchId == Guid.Empty || driverId == Guid.Empty)
        {
            return Result.Failure<DeliveryRoute>(RoutingErrors.RouteIdentifiersRequired);
        }

        string normalized = number.Trim().ToUpperInvariant();
        if (normalized.Length is 0 or > 60)
        {
            return Result.Failure<DeliveryRoute>(RoutingErrors.InvalidRouteNumber);
        }

        Result<string> vehicleNumber = OrderingText.Optional(vehicle, 50, RoutingErrors.TextTooLong);
        if (vehicleNumber.IsFailure)
        {
            return Result.Failure<DeliveryRoute>(vehicleNumber.Error);
        }

        return new DeliveryRoute
        {
            Id = Guid.NewGuid(),
            RouteNumber = normalized,
            VendorBranchId = branchId,
            ServiceDate = date,
            DriverId = driverId,
            VehicleNumber = vehicleNumber.Value,
            CreatedAtUtc = now
        };
    }

    public Result Dispatch(DateTime now)
    {
        if (Status == DeliveryRouteStatus.Dispatched)
        {
            return Result.Success();
        }

        if (Status != DeliveryRouteStatus.Planned)
        {
            return Result.Failure(RoutingErrors.RouteNotPlanned);
        }

        Status = DeliveryRouteStatus.Dispatched;
        DispatchedAtUtc = now;
        return Result.Success();
    }

    public Result Complete(DateTime now, bool allStopsTerminal)
    {
        if (Status == DeliveryRouteStatus.Completed)
        {
            return Result.Success();
        }

        if (Status != DeliveryRouteStatus.Dispatched)
        {
            return Result.Failure(RoutingErrors.RouteNotDispatched);
        }

        if (!allStopsTerminal)
        {
            return Result.Failure(RoutingErrors.RouteHasPendingStops);
        }

        Status = DeliveryRouteStatus.Completed;
        CompletedAtUtc = now;
        return Result.Success();
    }

    public Result Settle(DateTime now)
    {
        if (Status == DeliveryRouteStatus.Completed)
        {
            return Result.Success();
        }

        if (Status != DeliveryRouteStatus.Dispatched)
        {
            return Result.Failure(RoutingErrors.RouteNotDispatched);
        }

        Status = DeliveryRouteStatus.Completed;
        CompletedAtUtc = now;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status != DeliveryRouteStatus.Planned)
        {
            return Result.Failure(RoutingErrors.OnlyPlannedCanCancel);
        }

        Status = DeliveryRouteStatus.Cancelled;
        return Result.Success();
    }
}
