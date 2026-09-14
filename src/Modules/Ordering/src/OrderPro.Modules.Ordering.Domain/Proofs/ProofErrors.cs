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
}
