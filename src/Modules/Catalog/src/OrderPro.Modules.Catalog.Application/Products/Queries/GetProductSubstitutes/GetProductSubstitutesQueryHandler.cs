using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;

internal sealed class GetProductSubstitutesQueryHandler(
    IProductCardQueryRepository productCards,
    ICustomerStoreAccessApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryAvailabilityApi inventoryApi,
    IStorageProvider storage)
    : IQueryHandler<GetProductSubstitutesQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductSubstitutesQuery request,
        CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(request.Limit, 1, 10);
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(storefront.Error);
        }

        if (storefront.Value is null)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.StoreNotAllowed);
        }

        if (request.VisitorProductIds is { Count: 0 })
        {
            return Array.Empty<ProductCardResponse>();
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            request.VisitorVendorBranchId,
            productIds: null,
            request.VisitorProductIds,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(resolvedScope.Error);
        }

        StoreProductScope storeProducts = resolvedScope.Value;
        if (storeProducts.ProductIds.Length == 0)
        {
            return Array.Empty<ProductCardResponse>();
        }

        IReadOnlyList<ProductCardRow> sourceRows =
            await productCards.LoadActiveByIdsAsync([request.Id], cancellationToken: cancellationToken);
        if (sourceRows.Count == 0)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.NotFound(request.Id));
        }

        ProductCardRow source = sourceRows[0];
        IReadOnlyList<Guid> categoryIds = await productCards.LoadAssignedCategoryIdsAsync(request.Id, cancellationToken);

        const int candidateBatchSize = 50;
        var substitutes = new List<ProductCardResponse>(limit);
        int offset = 0;
        while (substitutes.Count < limit)
        {
            IReadOnlyList<ProductCardRow> rows = await productCards.LoadSubstituteCandidatesAsync(
                request.Id, source.BrandId, categoryIds, storeProducts.ProductIds, storefront.Value,
                offset, candidateBatchSize, cancellationToken);
            if (rows.Count == 0)
            {
                break;
            }

            IReadOnlyList<ProductCardResponse> composed =
                await CatalogProductComposer.ComposeAsync(productCards, request.UserId, rows, storage, cancellationToken: cancellationToken);
            composed = await storefrontPricing.ApplyAsync(
                composed,
                storefront.Value,
                storeProducts,
                request.CustomerId,
                request.StoreId,
                vendorId: null,
                quantities: null,
                cancellationToken);

            Result<IReadOnlyList<ProductCardResponse>> stockLookup = await StorefrontStock.ApplyAsync(
                inventoryApi, request.StoreId, composed, cancellationToken);
            if (stockLookup.IsFailure)
            {
                return Result.Failure<IReadOnlyList<ProductCardResponse>>(stockLookup.Error);
            }

            IReadOnlyList<ProductCardResponse> stocked = stockLookup.Value;
            substitutes.AddRange(stocked.Where(card => card.InStock == true));

            offset += rows.Count;
            if (rows.Count < candidateBatchSize)
            {
                break;
            }
        }

        return substitutes.Take(limit).ToArray();
    }

}
