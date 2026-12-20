using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Integrations.Pricing;

public sealed record VendorResponse(
    Guid VendorId,
    string VendorName,
    Guid BranchId,
    string BranchName);
