namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingSupplyOffer(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int? MinimumQuantity,
    string Status);
