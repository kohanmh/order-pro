namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;

public sealed record VendorBranchMethodRestrictionsResponse(
    Guid VendorBranchId,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds);
