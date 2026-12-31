using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

public sealed class VisitVerificationPolicy : Entity<Guid>
{
    private VisitVerificationPolicy()
    {
    }

    private VisitVerificationPolicy(Guid id, DateTime createdAtUtc)
        : base(id)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; } = null!;
    public bool IsDefault { get; private set; }
    public bool GpsEnabled { get; private set; }
    public int GpsMaxDistanceMeters { get; private set; }
    public bool NfcEnabled { get; private set; }
    public bool QrEnabled { get; private set; }
    public VerificationMode Mode { get; private set; }
    public bool AllowSupervisorOverride { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<VisitVerificationPolicy> Create(
        string name,
        bool gps,
        int distance,
        bool nfc,
        bool qr,
        VerificationMode mode,
        bool supervisor,
        bool isDefault,
        DateTime now)
    {
        var policy = new VisitVerificationPolicy(Guid.NewGuid(), now);

        Result configured = policy.Configure(name, gps, distance, nfc, qr, mode, supervisor, isDefault, now);
        return configured.IsFailure ? Result.Failure<VisitVerificationPolicy>(configured.Error) : policy;
    }

    public Result Configure(
        string name,
        bool gps,
        int distance,
        bool nfc,
        bool qr,
        VerificationMode mode,
        bool supervisor,
        bool isDefault,
        DateTime now)
    {
        if (distance is < 10 or > 5000)
        {
            return Result.Failure(VerificationErrors.InvalidDistance);
        }

        Result<string> nameText = FieldSalesText.Required(name, 120, VerificationErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return nameText;
        }

        Name = nameText.Value;
        GpsEnabled = gps;
        GpsMaxDistanceMeters = distance;
        NfcEnabled = nfc;
        QrEnabled = qr;
        Mode = mode;
        AllowSupervisorOverride = supervisor;
        IsDefault = isDefault;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public static class VerificationPolicyResolution
{
    public static bool CanCreate(bool alreadyHasDefault, bool proposedIsDefault) =>
        !proposedIsDefault || !alreadyHasDefault;

    public static Result<VisitVerificationPolicy> Resolve(
        VisitVerificationPolicy? routePolicy,
        VisitVerificationPolicy? defaultPolicy,
        DateTime now)
    {
        if (routePolicy is not null)
        {
            return routePolicy;
        }

        if (defaultPolicy is not null)
        {
            return defaultPolicy;
        }

        return VisitVerificationPolicy.Create(
            "Safe GPS default",
            true,
            150,
            false,
            false,
            VerificationMode.Any,
            true,
            false,
            now);
    }
}
