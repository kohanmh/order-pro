namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed record DiscountSupplyContext(
    Guid VendorId,
    Guid VendorBranchId);
