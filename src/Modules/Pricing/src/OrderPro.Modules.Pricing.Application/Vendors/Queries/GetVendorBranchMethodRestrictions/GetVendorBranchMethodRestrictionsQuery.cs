using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorBranchMethodRestrictions;

public sealed record VendorBranchMethodRestrictionsResponse(
    Guid VendorBranchId,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds);

public sealed record GetVendorBranchMethodRestrictionsQuery(Guid VendorBranchId)
    : IQuery<VendorBranchMethodRestrictionsResponse>;
