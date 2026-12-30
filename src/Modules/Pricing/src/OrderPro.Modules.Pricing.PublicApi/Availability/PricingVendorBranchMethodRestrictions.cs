namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorBranchMethodRestrictions(
    Guid VendorBranchId,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds);
