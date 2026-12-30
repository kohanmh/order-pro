namespace OrderPro.Modules.Pricing.PublicApi;

/// <summary>Read-only composition for consumer workflows requiring multiple Pricing capabilities.</summary>
public interface IPricingQueryApi : IPricingVendorDirectoryApi, IPricingAvailabilityApi, IPricingOfferApi, IPricingCoverageApi
{
}
