namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public static class VendorProductOwnership
{
    public static Result Ensure(Guid? productVendorId, Guid branchVendorId) =>
        productVendorId is Guid owner && owner != Guid.Empty && owner == branchVendorId
            ? Result.Success()
            : Result.Failure(VendorProductErrors.ProductVendorMismatch);
}
