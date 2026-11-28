
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;

public sealed class DiscountVendor : Entity
{
    private DiscountVendor()
    {
    }

    private DiscountVendor(Guid id, Guid discountId, Guid vendorId)
        : base(id)
    {
        DiscountId = discountId;
        VendorId = vendorId;
    }

    public Guid DiscountId { get; private set; }
    public Guid VendorId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountVendor> Create(Guid discountId, Guid vendorId)
    {
        if (discountId == Guid.Empty || vendorId == Guid.Empty)
        {
            return Result.Failure<DiscountVendor>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountVendor(Guid.NewGuid(), discountId, vendorId);
    }

    public static DiscountVendor Rehydrate(Guid id, Guid discountId, Guid vendorId) =>
        new(id, discountId, vendorId);
}
