namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorProfile(
    Guid Id,
    string Name,
    string? ImagePath);
