using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.UnitTests;

internal static class FieldSalesFactory
{
    public static T Value<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    public static RouteVisit PlanVisit(
        Guid? routeId = null,
        Guid? visitorId = null,
        Guid? storeId = null,
        Guid? customerId = null,
        DateOnly? date = null,
        int sequence = 1,
        string clientKey = "key",
        DateTime? now = null) =>
        Value(RouteVisit.Plan(
            routeId ?? Guid.NewGuid(),
            visitorId ?? Guid.NewGuid(),
            storeId ?? Guid.NewGuid(),
            customerId ?? Guid.NewGuid(),
            (date ?? DateOnly.FromDateTime(DateTime.UtcNow)).ToDateTime(TimeOnly.MinValue),
            sequence,
            clientKey,
            now ?? DateTime.UtcNow));

    public static VisitVerificationPolicy Policy(
        string name = "policy",
        bool gps = true,
        int distance = 150,
        bool nfc = false,
        bool qr = false,
        VerificationMode mode = VerificationMode.Any,
        bool supervisor = true,
        bool isDefault = false,
        DateTime? now = null) =>
        Value(VisitVerificationPolicy.Create(
            name,
            gps,
            distance,
            nfc,
            qr,
            mode,
            supervisor,
            isDefault,
            now ?? DateTime.UtcNow));

    public static RouteStore Stop(
        Guid? routeId = null,
        Guid? storeId = null,
        int sequence = 0,
        Guid? customerId = null,
        decimal? latitude = 35.7m,
        decimal? longitude = 51.4m,
        string? nfcTagUid = "TAG-1",
        string? qrCode = "QR-1")
    {
        RouteStore store = Value(RouteStore.Create(routeId ?? Guid.NewGuid(), storeId ?? Guid.NewGuid(), sequence));
        Assert.True(store.ConfigureTrustedStore(
            customerId ?? Guid.NewGuid(),
            latitude,
            longitude,
            nfcTagUid,
            qrCode).IsSuccess);
        return store;
    }

    public static RouteSchedule Schedule(int weekday, int weeks = 1, int offset = 0) =>
        Value(RouteSchedule.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            weekday,
            weeks,
            offset,
            true,
            new DateOnly(2000, 1, 1),
            null));

    public static VisitorProfile Visitor(
        Guid? userId = null,
        string code = "V1",
        Guid? supervisorId = null,
        DateTime? now = null) =>
        Value(VisitorProfile.Create(
            userId ?? Guid.NewGuid(),
            code,
            supervisorId,
            null,
            null,
            now ?? DateTime.UtcNow));
}
