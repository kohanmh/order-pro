using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Commerce;

internal static class CustomerCommerceScopeResolver
{
    internal static async Task<CustomerCommerceScope> ResolveAsync(
        ICustomerStoreAccessApi customers,
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        IReadOnlySet<string>? permissions,
        bool isVisitorSession,
        Guid pricingUserId,
        Guid? visitorVendorBranchId,
        CancellationToken cancellationToken)
    {
        bool accessible = actorUserId != Guid.Empty
            && customerId != Guid.Empty
            && storeId != Guid.Empty
            && await customers.IsStoreAccessibleAsync(actorUserId, customerId, storeId, cancellationToken);

        IReadOnlyList<Guid> vendorIds = [];
        IReadOnlyList<Guid> branchIds = [];
        IReadOnlyList<Guid> customerCategories = [];
        IReadOnlyList<Guid> storeCategories = [];
        if (accessible)
        {
            ResultBranches? branches = await ReadBranchesAsync(
                customers,
                actorUserId,
                customerId,
                storeId,
                isVisitorSession,
                cancellationToken);
            if (branches is null)
            {
                accessible = false;
            }
            else
            {
                vendorIds = branches.VendorIds;
                branchIds = branches.BranchIds;
                if (visitorVendorBranchId is Guid visitorBranch && visitorBranch != Guid.Empty)
                {
                    branchIds = [.. branchIds.Where(id => id == visitorBranch)];
                    vendorIds = [.. branches.Pairs.Where(pair => pair.BranchId == visitorBranch).Select(pair => pair.VendorId).Distinct()];
                }

                CustomerStorefrontAudienceLookup audience = await customers.GetStorefrontAudienceAsync(
                    actorUserId,
                    customerId,
                    storeId,
                    cancellationToken);
                if (audience.Status != CustomerStorefrontAudienceStatus.Accessible || audience.Audience is null)
                {
                    accessible = false;
                    vendorIds = [];
                    branchIds = [];
                }
                else
                {
                    customerCategories = audience.Audience.CustomerCategoryIds ?? [];
                    storeCategories = audience.Audience.StoreCategoryIds ?? [];
                }
            }
        }

        return new CustomerCommerceScope(
            actorUserId,
            customerId,
            storeId,
            pricingUserId == Guid.Empty ? actorUserId : pricingUserId,
            isVisitorSession,
            visitorVendorBranchId,
            vendorIds,
            branchIds,
            customerCategories,
            storeCategories,
            permissions ?? new HashSet<string>(StringComparer.Ordinal),
            accessible);
    }

    private static async Task<ResultBranches?> ReadBranchesAsync(
        ICustomerStoreAccessApi customers,
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerOrderableBranch>> loaded = await customers.GetOrderableBranchesAsync(
            actorUserId,
            customerId,
            storeId,
            delegated,
            cancellationToken);
        if (loaded.IsFailure)
        {
            return null;
        }

        (Guid BranchId, Guid VendorId)[] pairs =
        [
            .. loaded.Value.Select(item => (item.VendorBranchId, item.VendorId))
        ];
        return new ResultBranches(
            [.. pairs.Select(pair => pair.VendorId).Distinct()],
            [.. pairs.Select(pair => pair.BranchId).Distinct()],
            pairs);
    }

    private sealed record ResultBranches(
        IReadOnlyList<Guid> VendorIds,
        IReadOnlyList<Guid> BranchIds,
        IReadOnlyList<(Guid BranchId, Guid VendorId)> Pairs);
}
