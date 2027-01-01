using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Replaces client-supplied discount groups with the Customers public API result.
/// A failed lookup is not treated as an unrestricted audience.
/// </summary>
internal static class ServerDiscountAudience
{
    public static async Task<Result<(IReadOnlyList<Guid> CustomerCategoryIds, IReadOnlyList<Guid> StoreCategoryIds)>> ResolveAsync(
        ICustomerStoreAccessApi customerApi, ICustomerDirectoryApi customerDirectory,
        Guid userId,
        Guid customerId,
        Guid? storeId,
        CancellationToken cancellationToken)
    {
        if (customerId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<(IReadOnlyList<Guid>, IReadOnlyList<Guid>)>(DiscountErrors.AudienceUnavailable);
        }

        if (storeId is Guid scopedStore && scopedStore != Guid.Empty)
        {
            CustomerDiscountAudienceLookup lookup = await customerApi.GetDiscountAudienceAsync(
                userId,
                customerId,
                scopedStore,
                delegated: false,
                cancellationToken);
            if (!lookup.Succeeded || lookup.Audience is null)
            {
                return Result.Failure<(IReadOnlyList<Guid>, IReadOnlyList<Guid>)>(DiscountErrors.AudienceUnavailable);
            }

            return (lookup.Audience.CustomerCategoryIds, lookup.Audience.StoreCategoryIds);
        }

        if (!await customerApi.CanAccessFinancialScopeAsync(userId, customerId, cancellationToken))
        {
            return Result.Failure<(IReadOnlyList<Guid>, IReadOnlyList<Guid>)>(DiscountErrors.StoreNotAllowed);
        }

        Result<IReadOnlyList<Guid>> customerCategories =
            await customerDirectory.LookupAssignedCustomerCategoryIdsAsync(customerId, cancellationToken);
        if (customerCategories.IsFailure)
        {
            return Result.Failure<(IReadOnlyList<Guid>, IReadOnlyList<Guid>)>(DiscountErrors.AudienceUnavailable);
        }

        return (customerCategories.Value, Array.Empty<Guid>());
    }
}
