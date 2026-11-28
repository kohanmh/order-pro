using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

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
