using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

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
        IPricingVendorDirectoryApi pricing,
        IIdentityUserDirectoryApi identity,
        CancellationToken cancellationToken)
    {
        if (routes.Count == 0)
        {
            return routes;
        }

        Guid[] branchIds = [.. routes.Select(route => route.VendorBranch.Id).Where(id => id != Guid.Empty).Distinct()];
        Guid[] driverIds = [.. routes.Select(route => route.Driver.Id).Where(id => id != Guid.Empty).Distinct()];

        Dictionary<Guid, PricingVendorBranchLookup> branches = branchIds.Length == 0
            ? []
            : (await pricing.LookupVendorBranchesAsync(branchIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        IReadOnlyDictionary<Guid, IdentityUserLookup> drivers = driverIds.Length == 0
            ? new Dictionary<Guid, IdentityUserLookup>()
            : await identity.GetUsersByIdsAsync(driverIds, cancellationToken);

        return [.. routes.Select(route => route with
        {
            VendorBranch = new DeliveryRoutePartyRef(
                route.VendorBranch.Id,
                branches.TryGetValue(route.VendorBranch.Id, out PricingVendorBranchLookup? branch)
                    ? branch.Name
                    : string.Empty),
            Driver = new DeliveryRoutePartyRef(route.Driver.Id, DriverName(drivers, route.Driver.Id))
        })];
    }

    public static async Task<DeliveryRouteResponse> WithPartyNamesAsync(
        DeliveryRouteResponse route,
        IPricingVendorDirectoryApi pricing,
        IIdentityUserDirectoryApi identity,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DeliveryRouteResponse> enriched = await WithPartyNamesAsync(
            [route],
            pricing,
            identity,
            cancellationToken);
        return enriched[0];
    }

    private static string DriverName(IReadOnlyDictionary<Guid, IdentityUserLookup> drivers, Guid driverId)
    {
        if (!drivers.TryGetValue(driverId, out IdentityUserLookup? driver))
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