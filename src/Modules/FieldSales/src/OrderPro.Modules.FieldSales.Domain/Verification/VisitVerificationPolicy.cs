using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

public enum VerificationMode
{
    Any,
    All
}

public static class VerificationErrors
{
    public static readonly Error InvalidDistance =
        Error.Problem("Verification.InvalidDistance", "GPS distance must be between 10 and 5000 meters");

    public static readonly Error InvalidText =
        Error.Problem("Verification.InvalidText", "Required text is invalid");

    public static readonly Error DefaultAlreadyExists =
        Error.Conflict("Verification.DefaultAlreadyExists", "A default verification policy already exists");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("Verification.NameAlreadyExists", "Verification policy name already exists");

    public static Error NotFound(Guid policyId) =>
        Error.NotFound("Verification.NotFound", $"The verification policy with the identifier {policyId} was not found");

    public static readonly Error OverrideNotAllowed =
        Error.Conflict("Verification.OverrideNotAllowed", "Supervisor override is not allowed");

    public static readonly Error OverrideForbidden =
        Error.Problem("Verification.OverrideForbidden", "Actor is not the visitor supervisor and lacks manage permission");

    public static readonly Error InvalidMode =
        Error.Problem("Verification.InvalidMode", "Verification mode is invalid");
}

public sealed class VisitVerificationPolicy : Entity
{
    private VisitVerificationPolicy()
    {
    }

    public Guid Id { get; private set; }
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
        var policy = new VisitVerificationPolicy
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now
        };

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
