using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class RoutingMaps
{
    public static DeliverySlotResponse Slot(DeliverySlot slot, bool replayed, string vendorBranchName = "") =>
        Slot(
            slot.Id,
            slot.VendorBranchId,
            vendorBranchName,
            slot.ServiceDate,
            ToPersian(slot.ServiceDate),
            slot.StartsAt,
            slot.EndsAt,
            slot.CapacityOrders,
            slot.ReservedOrders,
            slot.RemainingCapacity,
            slot.IsActive,
            slot.RowVersion,
            replayed);

    public static DeliverySlotResponse Slot(
        DeliverySlotRow slot,
        string vendorBranchName,
        IDateTimeZoneConverter zones)
    {
        DateTime local = zones.ToLocal(DateTime.SpecifyKind(slot.ServiceDate, DateTimeKind.Utc));
        var serviceDate = DateOnly.FromDateTime(local);
        return Slot(
            slot.Id,
            slot.VendorBranchId,
            vendorBranchName,
            serviceDate,
            PersianDate.FromDateTime(local).ToString(),
            TimeOnly.FromTimeSpan(slot.StartsAt),
            TimeOnly.FromTimeSpan(slot.EndsAt),
            slot.CapacityOrders,
            slot.ReservedOrders,
            Math.Max(0, slot.CapacityOrders - slot.ReservedOrders),
            slot.IsActive,
            slot.RowVersion,
            false);
    }

    public static DeliveryRouteResponse Route(
        DeliveryRoute route,
        IEnumerable<RouteStop> stops,
        bool replayed) =>
        new(
            route.Id,
            route.RouteNumber,
            route.VendorBranchId,
            route.ServiceDate,
            route.DriverId,
            route.VehicleNumber,
            route.Status.ToString(),
            route.DispatchedAtUtc,
            route.CompletedAtUtc,
            RowVersionParser.ToBase64(route.RowVersion),
            replayed,
            stops.OrderBy(x => x.Sequence).Select(Stop).ToArray());

    public static RouteStopResponse Stop(RouteStop stop) =>
        new(
            stop.Id,
            stop.OrderId,
            stop.Sequence,
            stop.Status.ToString(),
            stop.DeliveryAddressSnapshot,
            stop.RecipientName,
            stop.RecipientPhone,
            stop.ProofSignatureObjectKey,
            stop.ProofPhotoObjectKey,
            stop.Latitude,
            stop.Longitude,
            stop.FailureReason,
            RowVersionParser.ToBase64(stop.RowVersion));

    public static DeliveryRouteResponse Route(
        DeliveryRouteRow route,
        IEnumerable<RouteStopRow> stops,
        bool replayed) =>
        new(
            route.Id,
            route.RouteNumber,
            route.VendorBranchId,
            DateOnly.FromDateTime(route.ServiceDate),
            route.DriverId,
            route.VehicleNumber,
            route.Status,
            route.DispatchedAtUtc,
            route.CompletedAtUtc,
            RowVersionParser.ToBase64(route.RowVersion),
            replayed,
            stops.OrderBy(x => x.Sequence).Select(Stop).ToArray());

    public static RouteStopResponse Stop(RouteStopRow stop) =>
        new(
            stop.Id,
            stop.OrderId,
            stop.Sequence,
            stop.Status,
            stop.DeliveryAddressSnapshot,
            stop.RecipientName,
            stop.RecipientPhone,
            stop.ProofSignatureObjectKey,
            stop.ProofPhotoObjectKey,
            stop.Latitude,
            stop.Longitude,
            stop.FailureReason,
            RowVersionParser.ToBase64(stop.RowVersion));

    private static DeliverySlotResponse Slot(
        Guid id,
        Guid vendorBranchId,
        string vendorBranchName,
        DateOnly serviceDate,
        string serviceDatePersian,
        TimeOnly startsAt,
        TimeOnly endsAt,
        int capacityOrders,
        int reservedOrders,
        int remainingCapacity,
        bool isActive,
        byte[] rowVersion,
        bool replayed) =>
        new(
            id,
            new DeliverySlotVendorBranchRef(vendorBranchId, vendorBranchName),
            serviceDate,
            serviceDatePersian,
            startsAt,
            endsAt,
            capacityOrders,
            reservedOrders,
            remainingCapacity,
            isActive,
            RowVersionParser.ToBase64(rowVersion),
            replayed);

    private static string ToPersian(DateOnly serviceDate) =>
        PersianDate.FromDateTime(serviceDate.ToDateTime(TimeOnly.MinValue)).ToString();
}