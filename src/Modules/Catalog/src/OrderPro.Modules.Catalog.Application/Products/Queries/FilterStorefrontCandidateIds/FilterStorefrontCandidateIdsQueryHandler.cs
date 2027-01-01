using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.FilterStorefrontCandidateIds;

internal sealed class FilterStorefrontCandidateIdsQueryHandler(
    IStorefrontProductQueryRepository repository,
    IStorefrontProductPricing storefrontPricing,
    IInventoryAvailabilityApi inventoryApi)
    : IQueryHandler<FilterStorefrontCandidateIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        FilterStorefrontCandidateIdsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.StoreId == Guid.Empty)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] requested = IdentifierNormalizer.DistinctPreserve(request.ProductIds);
        if (requested.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Guid[] brandIds = [.. (request.BrandIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] vendorIds = [.. (request.VendorIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        Guid[] categoryIds = [.. (request.CategoryIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        bool sortByPrice = string.Equals(request.SortBy, "price", StringComparison.OrdinalIgnoreCase);
        bool sortPriceDescending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<StorefrontCandidateRow> rows = await repository.GetStorefrontCandidatesAsync(requested, cancellationToken);
        if (rows.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        HashSet<Guid>? categoryMatches = null;
        if (categoryIds.Length > 0)
        {
            categoryMatches = await repository.GetMatchingStorefrontCategoriesAsync(requested, categoryIds, cancellationToken);
        }

        HashSet<Guid>? activeBrandIds = null;
        if (brandIds.Length > 0)
        {
            activeBrandIds = await repository.GetActiveStorefrontBrandsAsync(brandIds, cancellationToken);
        }

        HashSet<Guid> vendorFilter = vendorIds.Length == 0 ? [] : [.. vendorIds];
        var byId = rows.ToDictionary(row => row.Id);
        Guid[] filtered =
        [
            .. requested.Where(id =>
            {
                if (!byId.TryGetValue(id, out StorefrontCandidateRow? row))
                {
                    return false;
                }

                if (activeBrandIds is not null
                    && (row.BrandId is not Guid brandId || !activeBrandIds.Contains(brandId)))
                {
                    return false;
                }

                if (vendorFilter.Count > 0
                    && (row.VendorId is not Guid vendorId || !vendorFilter.Contains(vendorId)))
                {
                    return false;
                }

                return categoryMatches is null || categoryMatches.Contains(id);
            })
        ];
        if (filtered.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            visitorVendorBranchId: null,
            filtered,
            visitorProductIds: null,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(resolvedScope.Error);
        }

        StoreProductScope scope = resolvedScope.Value;
        if (vendorFilter.Count > 0)
        {
            scope = scope.RestrictToVendors(vendorFilter);
        }

        filtered = [.. filtered.Where(scope.ProductIds.Contains)];
        if (filtered.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        StorefrontOrderRow[] orderRows =
        [
            .. filtered.Select(id =>
            {
                StorefrontCandidateRow row = byId[id];
                return new StorefrontOrderRow(
                    row.Id,
                    row.Name ?? string.Empty,
                    row.BasePrice,
                    row.MinOrderQuantity,
                    row.PackSize,
                    row.MaxOrderQuantity);
            })
        ];

        ProductCardResponse[] rankingCards =
        [
            .. orderRows.Select(row => new ProductCardResponse
            {
                Id = row.Id,
                MinOrderQuantity = row.MinOrderQuantity,
                MaxOrderQuantity = row.MaxOrderQuantity,
                PackSize = row.PackSize,
                FirstValidOrderQuantity = Product.FirstPackMultiple(
                    row.MinOrderQuantity,
                    Math.Max(1, row.PackSize))
            })
        ];

        Result<IReadOnlyList<ProductCardResponse>> rankedLookup = await StorefrontStock.ApplyAsync(
            inventoryApi,
            request.StoreId,
            StorefrontProductPricing.CompleteOfferDetails(rankingCards, scope),
            cancellationToken);
        if (rankedLookup.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(rankedLookup.Error);
        }

        IReadOnlyList<ProductCardResponse> rankedStock = rankedLookup.Value;

        var stockGroups = rankedStock.ToDictionary(
            card => card.Id,
            card => StorefrontOrdering.StockGroup(card.InStock));

        Guid[] ordered = sortByPrice
            ? StorefrontOrdering.Order(orderRows, stockGroups, sortByPrice: true, sortPriceDescending)
            : StorefrontOrdering.OrderPreservingInput(filtered, stockGroups);

        return Result.Success<IReadOnlyList<Guid>>(ordered);
    }

    internal sealed record StorefrontCandidateRow(
        Guid Id,
        string? Name,
        decimal BasePrice,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        Guid? BrandId,
        Guid? VendorId);
}
