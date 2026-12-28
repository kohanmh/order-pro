namespace OrderPro.Modules.Assistant.Application.Commerce;

internal sealed record CustomerCommerceScope(
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    Guid PricingUserId,
    bool IsVisitorSession,
    Guid? VisitorVendorBranchId,
    IReadOnlyList<Guid> AllowedVendorIds,
    IReadOnlyList<Guid> AllowedVendorBranches,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlySet<string> Permissions,
    bool Accessible);
