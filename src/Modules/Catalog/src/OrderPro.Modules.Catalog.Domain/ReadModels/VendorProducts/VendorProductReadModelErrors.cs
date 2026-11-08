using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;

public static class VendorProductReadModelErrors
{
    public static Error NotFound(Guid vendorProductId) =>
        Error.NotFound(
            "VendorProductReadModels.NotFound",
            $"The vendor product read model with the identifier {vendorProductId} was not found");

    public static readonly Error Conflict =
        Error.Conflict(
            "VendorProductReadModels.Conflict",
            "Vendor product read model conflict");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict(
            "VendorProductReadModels.ConcurrencyConflict",
            "Vendor product read model changed since it was loaded");
}
