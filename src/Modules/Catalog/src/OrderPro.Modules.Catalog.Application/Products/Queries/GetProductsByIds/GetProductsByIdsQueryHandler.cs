using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

internal sealed class GetProductsByIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IStorageProvider storage)
    : IQueryHandler<GetProductsByIdsQuery, IReadOnlyList<GetProductsByIdsResponse>>
{
    public async Task<Result<IReadOnlyList<GetProductsByIdsResponse>>> Handle(
        GetProductsByIdsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> requested = request.ProductIds ?? [];
        if (requested.Count > 500 || requested.Any(x => x == Guid.Empty))
        {
            return Result.Failure<IReadOnlyList<GetProductsByIdsResponse>>(ProductErrors.InvalidProductIds);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<GetProductsByIdsResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return Array.Empty<GetProductsByIdsResponse>();
        }

        Guid[] ids = IdentifierNormalizer.DistinctPreserve(requested);
        if (request.VisitorProductIds is not null)
        {
            ids = [.. ids.Where(request.VisitorProductIds.Contains)];
            if (ids.Length == 0)
            {
                return Array.Empty<GetProductsByIdsResponse>();
            }
        }

        StoreProductScope storeProducts = StoreProductScope.Empty;
        if (storefront.Value is { } ctx)
        {
            storeProducts = await storefrontPricing.ResolveScopeAsync(
                ctx.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                ids,
                request.VisitorProductIds,
                cancellationToken);
            ids = [.. ids.Where(storeProducts.ProductIds.Contains)];
            if (ids.Length == 0)
            {
                return Array.Empty<GetProductsByIdsResponse>();
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        ids = await CatalogStorefrontScope.FilterAllowedIdsAsync(connection, ids, storefront.Value, cancellationToken);
        if (ids.Length == 0)
        {
            return Array.Empty<GetProductsByIdsResponse>();
        }

        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(
                connection, ids, compactForByIds: true,
                requireActiveCategory: request.CustomerId != Guid.Empty || storefront.Value is not null
                    || request.VisitorVendorBranchId.HasValue || request.VisitorProductIds is not null,
                cancellationToken: cancellationToken);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, compactForByIds: true, cancellationToken: cancellationToken);

        IReadOnlyList<ProductCardResponse> priced = await storefrontPricing.ApplyAsync(
            composed,
            storefront.Value,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            vendorId: null,
            quantities: null,
            cancellationToken);

        if (storefront.Value is not null)
        {
            IReadOnlyDictionary<Guid, bool> stock = await inventoryApi.GetPositiveStockMapAsync(
                request.StoreId,
                [
                    .. StoreBranchProductResolver.AvailabilityScopes(storeProducts, priced.Select(card => card.Id))
                        .Select(scope => new InventoryBranchProductScope(
                            scope.VendorBranchId,
                            scope.ProductIds))
                ],
                cancellationToken);

            HashSet<Guid> ambiguousProductIds = [.. storeProducts.Offers
                .GroupBy(offer => offer.ProductId)
                .Where(group => group.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
                .Select(group => group.Key)];
            var stocked = new List<ProductCardResponse>(priced.Count);
            foreach (ProductCardResponse card in priced)
            {
                bool available = await StorefrontStock.ForSelectedOfferAsync(
                    inventoryApi, request.StoreId, card, stock, ambiguousProductIds, cancellationToken);
                stocked.Add(card with { InStock = available });
            }

            priced = stocked;
        }

        var map = priced.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey)
            .Select(x => GetProductsByIdsResponse.FromCard(map[x], storefront.Value is not null))
            .ToArray();
    }

}
