using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;

internal sealed class GetPromotionCategoryProductIdsQueryHandler(
    IStorefrontProductQueryRepository repository,
    IProductCardQueryRepository productCards,
    ICustomerStoreAccessApi customerApi,
    IUserProductAccess productAccess)
    : IQueryHandler<GetPromotionCategoryProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetPromotionCategoryProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] categories = [.. request.CategoryIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] productIds = [.. (request.ProductIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        if (categories.Length == 0 && productIds.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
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

        Result<HashSet<Guid>?> allowedCategories = await UserCategoryScope.ExpandAsync(
            productAccess, productCards, request.UserId, cancellationToken);
        if (allowedCategories.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(allowedCategories.Error);
        }

        List<Guid> ids = await repository.LoadPromotionCandidatesAsync(categories, productIds, scope.Value, cancellationToken);
        ids = [.. ids.Distinct()];

        if (allowedCategories.Value is null)
        {
            return ids;
        }
        if (allowedCategories.Value.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        var permitted = new List<Guid>();
        foreach (Guid[] batch in ids.Chunk(500))
        {
            IEnumerable<CategoryLink> links = await repository.LoadPromotionCategoryLinksAsync(batch, cancellationToken);
            ILookup<Guid, Guid> byProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);
            permitted.AddRange(batch.Where(id => UserCategoryScope.Allows(
                allowedCategories.Value, byProduct[id])));
        }
        return permitted;
    }

    internal sealed record CategoryLink(Guid ProductId, Guid CategoryId);
}
