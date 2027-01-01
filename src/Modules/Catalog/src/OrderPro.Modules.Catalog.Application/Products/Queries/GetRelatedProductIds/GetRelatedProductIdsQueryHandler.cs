using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds;

internal sealed class GetRelatedProductIdsQueryHandler(
    IStorefrontProductQueryRepository repository,
    ICustomerStoreAccessApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IPricingQueryApi pricingApi,
    IInventoryAvailabilityApi inventoryApi)
    : IQueryHandler<GetRelatedProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetRelatedProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty || request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<Guid>>(ProductErrors.ContextRequired);
        }

        if (request.VisitorProductIds is { Count: 0 })
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi, request.UserId, request.CustomerId, request.StoreId, cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(storefront.Error);
        }
        if (storefront.Value is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        int limit = Math.Clamp(request.Limit, 1, 10);
        (ProductBrandRow? product, IReadOnlyList<CategoryLink> productCategories, IReadOnlyList<CategoryNode> categories) =
            await repository.GetRelatedProductSourceAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (productCategories.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] referenceCategoryIds = LowestCategoryIds(productCategories, categories);

        CandidateRow[] candidates = await repository.GetRelatedProductCandidatesAsync(
            request.ProductId, referenceCategoryIds, storefront.Value, cancellationToken);
        if (candidates.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] candidateIds = [.. candidates.Select(item => item.Id)];
        if (request.VisitorProductIds is not null)
        {
            candidateIds = [.. candidateIds.Where(request.VisitorProductIds.Contains)];
            if (candidateIds.Length == 0)
            {
                return Result.Success<IReadOnlyList<Guid>>([]);
            }
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            request.VisitorVendorBranchId,
            candidateIds,
            request.VisitorProductIds,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(resolvedScope.Error);
        }

        StoreProductScope scope = resolvedScope.Value;
        HashSet<Guid> eligibleIds = scope.ProductIds.ToHashSet();
        CandidateRow[] eligible = [.. candidates.Where(item => eligibleIds.Contains(item.Id))];
        if (eligible.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<IReadOnlyList<ProductCardResponse>> rankedLookup = await StorefrontStock.ForRankingAsync(
            inventoryApi, pricingApi, storefront.Value, scope,
            [.. eligible.Select(row => new ProductCardResponse
            {
                Id = row.Id,
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = row.PackSize,
                FirstValidOrderQuantity = Product.FirstPackMultiple(row.MinOrderQuantity, Math.Max(1, row.PackSize))
            })],
            cancellationToken);
        if (rankedLookup.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(rankedLookup.Error);
        }

        IReadOnlyList<ProductCardResponse> rankedStock = rankedLookup.Value;
        var stockGroups = rankedStock.ToDictionary(
            card => card.Id,
            card => StorefrontOrdering.StockGroup(card.InStock));
        return eligible
            .OrderBy(item => stockGroups.GetValueOrDefault(item.Id, StorefrontOrdering.UnknownStockGroup))
            .ThenBy(item => item.BrandId == product.BrandId ? 0 : 1)
            .ThenBy(item => item.Id)
            .Take(limit)
            .Select(item => item.Id)
            .ToArray();
    }

    private static Guid[] LowestCategoryIds(
        IReadOnlyList<CategoryLink> productCategories,
        IReadOnlyList<CategoryNode> categories)
    {
        var parents = categories.ToDictionary(item => item.Id, item => item.ParentId);
        var depths = new Dictionary<Guid, int>();
        int Depth(Guid id)
        {
            if (depths.TryGetValue(id, out int value))
            {
                return value;
            }
            int depth = 0;
            HashSet<Guid> seen = [];
            Guid? current = id;
            while (current is Guid categoryId && parents.TryGetValue(categoryId, out Guid? parent))
            {
                if (!seen.Add(categoryId))
                {
                    break;
                }
                depth++;
                current = parent;
            }
            depths[id] = depth;
            return depth;
        }

        int maxDepth = productCategories.Max(item => Depth(item.CategoryId));
        return productCategories
            .Where(item => Depth(item.CategoryId) == maxDepth)
            .Select(item => item.CategoryId)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
    }

    internal sealed record ProductBrandRow(Guid? BrandId);
    internal sealed record CategoryLink(Guid CategoryId, Guid? ParentId);
    internal sealed record CategoryNode(Guid Id, Guid? ParentId);
    internal sealed record CandidateRow(Guid Id, Guid? BrandId, int MinOrderQuantity, int MaxOrderQuantity, int PackSize);
}
