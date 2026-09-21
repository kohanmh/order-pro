using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class RoutingMaps
{
    public static DeliverySlotResponse Slot(DeliverySlot slot, bool replayed) =>
        new(
            slot.Id,
            slot.VendorBranchId,
            slot.ServiceDate,
            slot.StartsAt,
            slot.EndsAt,
            slot.CapacityOrders,
            slot.ReservedOrders,
            slot.RemainingCapacity,
            slot.IsActive,
            RowVersionParser.ToBase64(slot.RowVersion),
            replayed);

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

    public static DeliverySlotResponse Slot(DeliverySlotRow slot) =>
        new(
            slot.Id,
            slot.VendorBranchId,
            DateOnly.FromDateTime(slot.ServiceDate),      // ← DateTime → DateOnly
            TimeOnly.FromTimeSpan(slot.StartsAt),          // ← TimeSpan → TimeOnly
            TimeOnly.FromTimeSpan(slot.EndsAt),
            slot.CapacityOrders,
            slot.ReservedOrders,
            Math.Max(0, slot.CapacityOrders - slot.ReservedOrders),
            slot.IsActive,
            RowVersionParser.ToBase64(slot.RowVersion),
            false);
}