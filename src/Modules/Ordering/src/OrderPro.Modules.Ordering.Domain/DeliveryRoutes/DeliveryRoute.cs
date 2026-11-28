
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Domain.DeliveryRoutes;

public sealed class DeliveryRoute : AggregateRoot
{
    private DeliveryRoute()
    {
    }

    private DeliveryRoute(
        Guid id,
        string routeNumber,
        Guid vendorBranchId,
        DateOnly serviceDate,
        Guid driverId,
        string vehicleNumber,
        DateTime createdAtUtc)
        : base(id)
    {
        RouteNumber = routeNumber;
        VendorBranchId = vendorBranchId;
        ServiceDate = serviceDate;
        DriverId = driverId;
        VehicleNumber = vehicleNumber;
        CreatedAtUtc = createdAtUtc;
    }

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

        return new DeliveryRoute(
            Guid.NewGuid(),
            normalized,
            branchId,
            date,
            driverId,
            vehicleNumber.Value,
            now);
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
