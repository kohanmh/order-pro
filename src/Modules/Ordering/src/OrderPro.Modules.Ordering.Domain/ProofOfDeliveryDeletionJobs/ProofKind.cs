

namespace OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;

public enum ProofKind
{
    Signature,
    Photo
}

public sealed record ExpiredProofReference(string StoredName, ProofKind Kind);
