using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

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
        bool replayed,
        string vendorBranchName = "",
        string driverName = "") =>
        new(
            route.Id,
            route.RouteNumber,
            new DeliveryRoutePartyRef(route.VendorBranchId, vendorBranchName),
            route.ServiceDate,
            new DeliveryRoutePartyRef(route.DriverId, driverName),
            route.VehicleNumber,
            OrderingStatusDisplay.DeliveryRoute(route.Status),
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
            OrderingStatusDisplay.RouteStop(stop.Status),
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
        bool replayed,
        string vendorBranchName = "",
        string driverName = "") =>
        new(
            route.Id,
            route.RouteNumber,
            new DeliveryRoutePartyRef(route.VendorBranchId, vendorBranchName),
            DateOnly.FromDateTime(route.ServiceDate),
            new DeliveryRoutePartyRef(route.DriverId, driverName),
            route.VehicleNumber,
            OrderingStatusDisplay.DeliveryRoute(route.Status),
            route.DispatchedAtUtc,
            route.CompletedAtUtc,
            RowVersionParser.ToBase64(route.RowVersion),
            replayed,
            stops.OrderBy(x => x.Sequence).Select(Stop).ToArray());

    public static async Task<IReadOnlyList<DeliveryRouteResponse>> WithPartyNamesAsync(
        IReadOnlyList<DeliveryRouteResponse> routes,
        IVendorBranchLookupClient vendorBranches,
        IUserDirectoryClient users,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (routes.Count == 0)
        {
            return routes;
        }

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranches.GetByIdsAsync(
            [.. routes.Select(route => route.VendorBranch.Id).Distinct()],
            accessToken,
            cancellationToken);
        IReadOnlyDictionary<Guid, UserDirectoryItem> drivers = await users.GetByIdsAsync(
            [.. routes.Select(route => route.Driver.Id).Distinct()],
            accessToken,
            cancellationToken);

        return [.. routes.Select(route => route with
        {
            VendorBranch = new DeliveryRoutePartyRef(
                route.VendorBranch.Id,
                branches.TryGetValue(route.VendorBranch.Id, out VendorBranchLookupItem? branch)
                    ? branch.Name
                    : string.Empty),
            Driver = new DeliveryRoutePartyRef(route.Driver.Id, DriverName(drivers, route.Driver.Id))
        })];
    }

    public static async Task<DeliveryRouteResponse> WithPartyNamesAsync(
        DeliveryRouteResponse route,
        IVendorBranchLookupClient vendorBranches,
        IUserDirectoryClient users,
        string accessToken,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DeliveryRouteResponse> enriched = await WithPartyNamesAsync(
            [route],
            vendorBranches,
            users,
            accessToken,
            cancellationToken);
        return enriched[0];
    }

    private static string DriverName(IReadOnlyDictionary<Guid, UserDirectoryItem> drivers, Guid driverId)
    {
        if (!drivers.TryGetValue(driverId, out UserDirectoryItem? driver))
        {
            return string.Empty;
        }

        return $"{driver.FirstName} {driver.LastName}".Trim();
    }

    public static RouteStopResponse Stop(RouteStopRow stop) =>
        new(
            stop.Id,
            stop.OrderId,
            stop.Sequence,
            OrderingStatusDisplay.RouteStop(stop.Status),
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