using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Builds a server-owned discount scope from Customers and Catalog public APIs.
/// Client-supplied category lists are never treated as audience authority.
/// </summary>
internal sealed class DiscountEvaluationContextResolver(
    ICustomerStoreAccessApi customerApi, ICustomerDirectoryApi customerDirectory,
    ICatalogPromotionApi catalogApi)
    : IDiscountEvaluationContextResolver
{
    private const int ProductFactsBatchSize = 100;

    public async Task<Result<DiscountEvaluationContext>> ResolveStorefrontAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        DiscountEvaluationPurpose purpose,
        DateTime evaluationTimeUtc,
        Guid? visitorVendorBranchId = null,
        IReadOnlyCollection<Guid>? productIds = null,
        IReadOnlyCollection<string>? couponCodes = null,
        Guid? paymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure<DiscountEvaluationContext>(DiscountErrors.StoreScopeRequired);
        }

        CustomerStorefrontAudienceLookup lookup = userId == Guid.Empty
            ? await ResolveAudienceWithoutUserAsync(customerId, storeId, cancellationToken)
            : await customerApi.GetStorefrontAudienceAsync(userId, customerId, storeId, cancellationToken);
        Result<CustomerStorefrontAudience> audienceResult =
            GetMobilePromotionsQueryHandler.ResolveAudience(lookup);
        if (audienceResult.IsFailure)
        {
            return Result.Failure<DiscountEvaluationContext>(audienceResult.Error);
        }

        CustomerStorefrontAudience audience = audienceResult.Value;
        (IReadOnlyList<DiscountSupplyContext> supplies, IReadOnlyList<Guid> assignedVendorIds) =
            await LoadSuppliesAsync(
                userId,
                customerId,
                storeId,
                visitorVendorBranchId,
                cancellationToken);
        if (supplies.Count == 0)
        {
            return new DiscountEvaluationContext(
                userId == Guid.Empty ? null : userId,
                audience.CustomerId,
                storeId,
                audience.CustomerCategoryIds,
                audience.StoreCategoryIds,
                [],
                [],
                [],
                couponCodes ?? [],
                paymentMethodId,
                visitorVendorBranchId,
                evaluationTimeUtc,
                purpose,
                DiscountScopeState.Empty,
                assignedVendorIds);
        }

        IReadOnlyList<DiscountProductContext> products = [];
        if (productIds is { Count: > 0 })
        {
            Result<IReadOnlyList<DiscountProductContext>> productResult = await LoadProductsAsync(
                productIds,
                audience.CustomerId,
                storeId,
                userId,
                supplies,
                assignedVendorIds,
                cancellationToken);
            if (productResult.IsFailure)
            {
                return Result.Failure<DiscountEvaluationContext>(productResult.Error);
            }

            products = productResult.Value;
        }

        return new DiscountEvaluationContext(
            userId == Guid.Empty ? null : userId,
            audience.CustomerId,
            storeId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            [],
            supplies,
            products,
            couponCodes ?? [],
            paymentMethodId,
            visitorVendorBranchId,
            evaluationTimeUtc,
            purpose,
            DiscountScopeState.Resolved,
            assignedVendorIds);
    }

    public async Task<Result<DiscountEvaluationContext>> ResolveCustomerAsync(
        Guid customerId,
        DiscountEvaluationPurpose purpose,
        DateTime evaluationTimeUtc,
        IReadOnlyCollection<string>? couponCodes = null,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure<DiscountEvaluationContext>(DiscountErrors.InvalidPreview);
        }

        IReadOnlyList<Guid> customerCategoryIds =
            await customerDirectory.GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken);
        return new DiscountEvaluationContext(
            null,
            customerId,
            null,
            customerCategoryIds,
            [],
            [],
            [],
            [],
            couponCodes ?? [],
            null,
            null,
            evaluationTimeUtc,
            purpose,
            DiscountScopeState.Unrestricted);
    }

    private async Task<CustomerStorefrontAudienceLookup> ResolveAudienceWithoutUserAsync(
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (!await customerApi.IsStoreAccessibleAsync(Guid.Empty, customerId, storeId, cancellationToken))
        {
            return new CustomerStorefrontAudienceLookup(CustomerStorefrontAudienceStatus.StoreNotAllowed, null);
        }

        IReadOnlyList<Guid> customerCategoryIds =
            await customerDirectory.GetAssignedCustomerCategoryIdsAsync(customerId, cancellationToken);
        IReadOnlyList<Guid> storeCategoryIds =
            await customerDirectory.GetAssignedStoreCategoryIdsAsync(storeId, cancellationToken);
        return new CustomerStorefrontAudienceLookup(
            CustomerStorefrontAudienceStatus.Accessible,
            new CustomerStorefrontAudience(customerId, storeId, customerCategoryIds, storeCategoryIds));
    }

    private async Task<(IReadOnlyList<DiscountSupplyContext> Supplies, IReadOnlyList<Guid> AssignedVendorIds)> LoadSuppliesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid? visitorVendorBranchId,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerOrderableBranch>> orderable =
            await customerApi.GetOrderableBranchesAsync(
                userId,
                customerId,
                storeId,
                delegated: false,
                cancellationToken);
        IReadOnlyList<CustomerOrderableBranch> branches;
        bool mappingMissing = !orderable.IsSuccess
            && string.Equals(
                orderable.Error.Code,
                "Customers.OrderableBranchVendorMappingMissing",
                StringComparison.Ordinal);
        if (orderable.IsSuccess)
        {
            branches = orderable.Value;
        }
        else if (userId == Guid.Empty || mappingMissing)
        {
            IReadOnlyList<Guid> branchIds =
                await customerDirectory.GetStoreVendorBranchIdsAsync(storeId, cancellationToken);
            branches = [.. branchIds.Select(id => new CustomerOrderableBranch(id, Guid.Empty))];
        }
        else
        {
            branches = [];
        }

        if (visitorVendorBranchId is Guid visitorBranch && visitorBranch != Guid.Empty)
        {
            branches = [.. branches.Where(branch => branch.VendorBranchId == visitorBranch)];
        }

        IReadOnlyList<Guid> assignedVendorIds =
            await customerDirectory.GetAssignedVendorIdsForStoreAsync(storeId, cancellationToken);
        DiscountSupplyContext[] supplies =
        [
            .. branches
                .Where(branch => branch.VendorBranchId != Guid.Empty)
                .Select(branch => new DiscountSupplyContext(branch.VendorId, branch.VendorBranchId))
        ];
        return (supplies, assignedVendorIds);
    }

    private async Task<Result<IReadOnlyList<DiscountProductContext>>> LoadProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<DiscountSupplyContext> supplies,
        IReadOnlyList<Guid> assignedVendorIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Array.Empty<DiscountProductContext>();
        }

        var branchByVendor = supplies
            .Where(supply => supply.VendorId != Guid.Empty)
            .GroupBy(supply => supply.VendorId)
            .ToDictionary(group => group.Key, group => group.First().VendorBranchId);
        var allowedVendors = new HashSet<Guid>(
        [
            .. branchByVendor.Keys,
            .. assignedVendorIds.Where(id => id != Guid.Empty)
        ]);

        var products = new List<DiscountProductContext>(ids.Length);
        foreach (Guid[] batch in ids.Chunk(ProductFactsBatchSize))
        {
            Result<IReadOnlyList<CatalogProductDiscountFacts>> facts =
                await catalogApi.GetProductDiscountFactsManyAsync(
                    batch,
                    customerId,
                    storeId,
                    userId,
                    cancellationToken);
            if (facts.IsFailure)
            {
                return Result.Failure<IReadOnlyList<DiscountProductContext>>(facts.Error);
            }

            foreach (CatalogProductDiscountFacts fact in facts.Value)
            {
                if (fact.VendorId == Guid.Empty || !allowedVendors.Contains(fact.VendorId))
                {
                    continue;
                }

                branchByVendor.TryGetValue(fact.VendorId, out Guid branchId);
                products.Add(new DiscountProductContext(
                    fact.ProductId,
                    fact.VendorId,
                    branchId,
                    Guid.Empty,
                    fact.CategoryIds,
                    Math.Max(0, fact.PiecesPerCarton)));
            }
        }

        return products;
    }
}
