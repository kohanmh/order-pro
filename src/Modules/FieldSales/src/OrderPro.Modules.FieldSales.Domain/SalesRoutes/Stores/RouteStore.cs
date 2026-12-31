using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class RouteStore : Entity<Guid>
{
    private RouteStore()
    {
    }

    private RouteStore(Guid id)
        : base(id)
    {
    }

    public Guid RouteId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid CustomerId { get; private set; }
    public int Sequence { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool StoreIsActive { get; private set; } = true;
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public string NfcTagUid { get; private set; } = string.Empty;
    public string QrCode { get; private set; } = string.Empty;

    public SalesRoute Route { get; private set; } = null!;

    public static Result<RouteStore> Create(Guid routeId, Guid storeId, int sequence)
    {
        var store = new RouteStore(Guid.NewGuid());
        Result membership = store.ConfigureMembership(routeId, storeId, sequence);
        return membership.IsFailure ? Result.Failure<RouteStore>(membership.Error) : store;
    }

    public Result ConfigureMembership(Guid routeId, Guid storeId, int sequence)
    {
        if (routeId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.RouteAndStoreRequired);
        }

        if (sequence < 0)
        {
            return Result.Failure(SalesRouteErrors.InvalidSequence);
        }

        RouteId = routeId;
        StoreId = storeId;
        Sequence = sequence;
        return Result.Success();
    }

    public Result ConfigureTrustedStore(
        Guid customerId,
        decimal? latitude,
        decimal? longitude,
        string? nfcTagUid,
        string? qrCode)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.CustomerRequired);
        }

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            return Result.Failure(SalesRouteErrors.InvalidCoordinates);
        }

        string nfc = (nfcTagUid ?? string.Empty).Trim();
        string qr = (qrCode ?? string.Empty).Trim();
        if (nfc.Length > 64 || qr.Length > 64)
        {
            return Result.Failure(SalesRouteErrors.VerificationReferenceTooLong);
        }

        CustomerId = customerId;
        Latitude = latitude;
        Longitude = longitude;
        NfcTagUid = nfc;
        QrCode = qr;
        return Result.Success();
    }

    public void ConfigureAvailability(bool membershipIsActive, bool storeIsActive)
    {
        IsActive = membershipIsActive;
        StoreIsActive = storeIsActive;
    }
}
#pragma warning restore CA1711, S2166
