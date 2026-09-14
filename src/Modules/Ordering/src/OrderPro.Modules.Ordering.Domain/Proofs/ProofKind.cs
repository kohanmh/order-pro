namespace OrderPro.Modules.Ordering.Domain.Proofs;

public enum ProofKind
{
    Signature,
    Photo
}

public sealed record ExpiredProofReference(string StoredName, ProofKind Kind);
