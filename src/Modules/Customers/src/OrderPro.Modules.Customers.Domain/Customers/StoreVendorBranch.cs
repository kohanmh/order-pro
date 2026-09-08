namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class StoreVendorBranch
{
    private StoreVendorBranch() { }
    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid VendorId { get; private set; }
    public Guid VendorBranchId { get; private set; }

    public static StoreVendorBranch Create(Guid storeId, Guid vendorId, Guid vendorBranchId)
    {
        return new StoreVendorBranch
        {
            Id = Guid.NewGuid(),
            StoreId = storeId,
            VendorId = vendorId,
            VendorBranchId = vendorBranchId
        };
    }
}