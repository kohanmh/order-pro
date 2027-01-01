using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionStoreProductIds;

internal sealed class GetPromotionStoreProductIdsQueryHandler(
    IStorefrontProductQueryRepository repository,
    ICustomerStoreAccessApi customerApi,
    IStorefrontProductPricing storefrontPricing)
    : IQueryHandler<GetPromotionStoreProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPromotionStoreProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.StoreUnavailable);
        }

        Result<CatalogStorefrontContext?> scope = await CatalogStorefrontScope.ResolveAsync(
            customerApi, request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(scope.Error);
        }
        if (scope.Value is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] catalogIds = await repository.GetPromotionStoreProductIdsAsync(scope.Value, cancellationToken);
        if (catalogIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<Guid[]> eligibleResult = await storefrontPricing.EligibleProductIdsAsync(
            request.StoreId, null, null, catalogIds, null, cancellationToken);
        if (eligibleResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(eligibleResult.Error);
        }

        Guid[] eligibleIds = eligibleResult.Value;
        Guid[] orderedIds = [.. eligibleIds.Distinct().OrderBy(id => id)];
        return Result.Success<IReadOnlyList<Guid>>(orderedIds);
    }
}
