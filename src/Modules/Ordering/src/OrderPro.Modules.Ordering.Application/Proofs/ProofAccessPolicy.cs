

namespace OrderPro.Modules.Ordering.Application.Proofs;

internal static class ProofAccessPolicy
{
    public static bool CanRead(Guid user, bool admin, Guid driver, Guid owner) =>
        user != Guid.Empty && (admin || driver == user || owner == user);
}
