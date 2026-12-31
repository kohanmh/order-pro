namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>Cart scope used to pre-filter discount schemes before detail load.</summary>
internal sealed record DiscountSchemeScope(
    IReadOnlyCollection<Guid> ProductIds,
    IReadOnlyCollection<Guid> CategoryIds,
    Guid? CustomerId,
    IReadOnlyCollection<Guid> CustomerCategoryIds,
    IReadOnlyCollection<Guid> StoreCategoryIds,
    IReadOnlyCollection<Guid> VendorIds,
    bool FilterAudienceCategories = false,
    bool FilterVendors = false,
    Guid? StoreId = null,
    IReadOnlyCollection<Guid>? VendorBranchIds = null,
    DiscountScopeState State = DiscountScopeState.Unrestricted,
    bool PublicAudienceOnly = false);
