using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Integrations.Pricing;

public sealed record ActiveVendorCatalogItem(
    Guid Id,
    string Name,
    string? ImagePath);
