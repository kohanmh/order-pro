using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Integrations.Pricing;

public sealed record VendorBranchLookup(
    Guid Id,
    string Name,
    string Code,
    Guid VendorId,
    string VendorName);
