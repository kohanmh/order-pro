using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountVendor : Entity
{
    private DiscountVendor()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid VendorId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountVendor> Create(Guid discountId, Guid vendorId)
    {
        if (discountId == Guid.Empty || vendorId == Guid.Empty)
        {
            return Result.Failure<DiscountVendor>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountVendor
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            VendorId = vendorId
        };
    }

    public static DiscountVendor Rehydrate(Guid id, Guid discountId, Guid vendorId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            VendorId = vendorId
        };
}
