namespace OrderPro.Modules.Pricing.Presentation;

internal static class Permissions
{
    internal const string ReadVendors = "vendors-read";
    internal const string GetVendors = ReadVendors;
    internal const string CreateVendors = "vendors-create";
    internal const string UpdateVendors = "vendors-update";
    internal const string DeleteVendors = "vendors-delete";
    internal const string ImportVendors = "vendors-import";
    internal const string ExportVendors = "vendors-export";

    internal const string ReadVendorBranches = "vendor-branches-read";
    internal const string CreateVendorBranches = "vendor-branches-create";
    internal const string UpdateVendorBranches = "vendor-branches-update";
    internal const string DeleteVendorBranches = "vendor-branches-delete";
    internal const string ImportVendorBranches = "vendor-branches-import";
    internal const string ExportVendorBranches = "vendor-branches-export";

    internal const string ReadVendorProducts = "vendor-products-read";
    internal const string CreateVendorProducts = "vendor-products-create";
    internal const string UpdateVendorProducts = "vendor-products-update";
    internal const string DeleteVendorProducts = "vendor-products-delete";
    internal const string ImportVendorProducts = "vendor-products-import";
    internal const string ExportVendorProducts = "vendor-products-export";

    internal const string ReadVendorPrices = "vendor-prices-read";
    internal const string CreateVendorPrices = "vendor-prices-create";
    internal const string UpdateVendorPrices = "vendor-prices-update";
    internal const string DeleteVendorPrices = "vendor-prices-delete";

    /// <summary>Customer app: list prices, offers, effective prices.</summary>
    internal const string CustomerPricingRead = "customer-pricing:read";
}
