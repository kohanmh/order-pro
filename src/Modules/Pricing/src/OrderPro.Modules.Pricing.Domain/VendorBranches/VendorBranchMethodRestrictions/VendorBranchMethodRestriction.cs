using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;

public sealed class VendorBranchMethodRestriction : Entity<Guid>
{
    private VendorBranchMethodRestriction()
    {
    }

    private VendorBranchMethodRestriction(
        Guid id,
        Guid vendorBranchId,
        BranchMethodKind kind,
        Guid methodId) : base(id)
    {
        VendorBranchId = vendorBranchId;
        Kind = kind;
        MethodId = methodId;
    }

    public Guid VendorBranchId { get; private set; }
    public BranchMethodKind Kind { get; private set; }
    public Guid MethodId { get; private set; }

    public VendorBranch VendorBranch { get; private set; } = null!;

    public static Result<VendorBranchMethodRestriction> Create(
        Guid vendorBranchId,
        BranchMethodKind kind,
        Guid methodId)
    {
        if (vendorBranchId == Guid.Empty || methodId == Guid.Empty)
        {
            return Result.Failure<VendorBranchMethodRestriction>(VendorBranchErrors.RestrictionIdentifiersRequired);
        }

        return new VendorBranchMethodRestriction(Guid.NewGuid(), vendorBranchId, kind, methodId);
    }
}
