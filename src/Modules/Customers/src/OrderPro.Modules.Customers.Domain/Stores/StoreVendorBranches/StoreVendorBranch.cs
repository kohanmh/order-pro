using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;

public sealed class StoreVendorBranch
{
    private StoreVendorBranch()
    {
    }

    private StoreVendorBranch(Guid id, Guid storeId, Guid vendorId, Guid vendorBranchId)
    {
        Id = id;
        StoreId = storeId;
        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
    }

    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid VendorId { get; private set; }
    public Guid VendorBranchId { get; private set; }

    public Store Store { get; private set; } = null!;

    public static Result<StoreVendorBranch> Create(
        Guid storeId,
        Guid vendorId,
        Guid vendorBranchId,
        Guid actualBranchVendorId) =>
        Create(Guid.NewGuid(), storeId, vendorId, vendorBranchId, actualBranchVendorId);

    public static Result<StoreVendorBranch> Create(
        Guid id,
        Guid storeId,
        Guid vendorId,
        Guid vendorBranchId,
        Guid actualBranchVendorId)
    {
        if (id == Guid.Empty || storeId == Guid.Empty || vendorId == Guid.Empty || vendorBranchId == Guid.Empty)
        {
            return Result.Failure<StoreVendorBranch>(StoreErrors.VendorIdentifiersRequired);
        }

        if (vendorId != actualBranchVendorId)
        {
            return Result.Failure<StoreVendorBranch>(StoreErrors.VendorBranchMismatch);
        }

        return new StoreVendorBranch(id, storeId, vendorId, vendorBranchId);
    }
}
