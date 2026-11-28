
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

public static class ProofKindParser
{
    public static bool TryParse(string? value, out ProofKind kind)
    {
        if (string.Equals(value, "signature", StringComparison.OrdinalIgnoreCase))
        {
            kind = ProofKind.Signature;
            return true;
        }

        if (string.Equals(value, "photo", StringComparison.OrdinalIgnoreCase))
        {
            kind = ProofKind.Photo;
            return true;
        }

        kind = default;
        return false;
    }
}
