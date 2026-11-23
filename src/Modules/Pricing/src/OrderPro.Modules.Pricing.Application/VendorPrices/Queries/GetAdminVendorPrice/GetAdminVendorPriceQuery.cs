namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

public sealed record GetAdminVendorPriceQuery(Guid Id) : IQuery<VendorPriceAdminDetailResponse>;
