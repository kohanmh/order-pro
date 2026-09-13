using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Domain.Customers;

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

    public static StoreVendorBranch Create(Guid storeId, Guid vendorId, Guid vendorBranchId)
    {
        return new StoreVendorBranch(Guid.NewGuid(), storeId, vendorId, vendorBranchId);
    }
}
