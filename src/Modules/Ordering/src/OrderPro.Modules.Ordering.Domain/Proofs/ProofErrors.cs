using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Proofs;

public static class ProofErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Proofs.IdentifiersRequired", "Deletion job identifiers are required");

    public static readonly Error InvalidStoredName =
        Error.Problem("Proofs.InvalidStoredName", "Stored proof object name is invalid");

    public static readonly Error JobBusy =
        Error.Problem("Proofs.JobBusy", "proof_deletion_job_busy");

    public static readonly Error LeaseLost =
        Error.Problem("Proofs.LeaseLost", "proof_deletion_lease_lost");

    public static readonly Error ContentTypeInvalid =
        Error.Problem("Proofs.ContentTypeInvalid", "proof_content_type_invalid");

    public static readonly Error SizeInvalid =
        Error.Problem("Proofs.SizeInvalid", "proof_size_invalid");

    public static readonly Error ContentInvalid =
        Error.Problem("Proofs.ContentInvalid", "proof_content_invalid");

    public static readonly Error StoreUnavailable =
        Error.NotFound("Proofs.StoreUnavailable", "Proof storage is not configured");

    public static readonly Error NotFound =
        Error.NotFound("Proofs.NotFound", "Proof object was not found");
}
