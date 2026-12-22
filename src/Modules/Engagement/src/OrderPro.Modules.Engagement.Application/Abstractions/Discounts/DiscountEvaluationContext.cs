namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed record DiscountEvaluationContext(
    Guid? ActorUserId,
    Guid? CustomerId,
    Guid? StoreId,
    IReadOnlyCollection<Guid> CustomerCategoryIds,
    IReadOnlyCollection<Guid> StoreCategoryIds,
    IReadOnlyCollection<Guid> AllowedCategoryIds,
    IReadOnlyCollection<DiscountSupplyContext> Supplies,
    IReadOnlyCollection<DiscountProductContext> Products,
    IReadOnlyCollection<string> CouponCodes,
    Guid? PaymentMethodId,
    Guid? VisitorVendorBranchId,
    DateTime EvaluationTimeUtc,
    DiscountEvaluationPurpose Purpose,
    DiscountScopeState State,
    IReadOnlyCollection<Guid>? AssignedVendorIds = null)
{
    public IReadOnlyCollection<Guid> VendorIds =>
        [.. Supplies.Select(supply => supply.VendorId)
            .Concat(AssignedVendorIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()];

    public IReadOnlyCollection<Guid> VendorBranchIds =>
        [.. Supplies.Select(supply => supply.VendorBranchId).Where(id => id != Guid.Empty).Distinct()];

    public bool HasStoreScope => StoreId is Guid storeId && storeId != Guid.Empty;

    public DiscountSchemeScope ToSchemeScope(
        IReadOnlyCollection<Guid> productIds,
        IReadOnlyCollection<Guid> categoryIds,
        bool filterAudienceCategories = true) =>
        new(
            productIds,
            categoryIds,
            CustomerId,
            CustomerCategoryIds,
            StoreCategoryIds,
            VendorIds,
            filterAudienceCategories,
            FilterVendors: HasStoreScope,
            StoreId: StoreId,
            VendorBranchIds: VendorBranchIds,
            State: State);
}
