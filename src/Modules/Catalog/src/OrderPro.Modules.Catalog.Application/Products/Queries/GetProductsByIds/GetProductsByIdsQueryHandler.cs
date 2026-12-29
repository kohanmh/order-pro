using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

internal sealed class GetProductsByIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IProductStockAlertRepository productStockAlerts,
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

        HashSet<Guid> selectedVendorIds = [.. (request.VendorIds ?? []).Where(id => id != Guid.Empty)];
        bool includeCatalogPreview = storefront.Value is not null && CatalogVendorPreview.CanShow(
            request.VisitorVendorBranchId, request.VisitorProductIds);
        if (storefront.Value is null && (request.StoreId != Guid.Empty || selectedVendorIds.Count > 0))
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
            Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
                ctx.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                ids,
                request.VisitorProductIds,
                cancellationToken);
            if (resolvedScope.IsFailure)
            {
                return Result.Failure<IReadOnlyList<GetProductsByIdsResponse>>(resolvedScope.Error);
            }

            storeProducts = resolvedScope.Value.RestrictToVendors(selectedVendorIds);
            if (!includeCatalogPreview)
            {
                ids = [.. ids.Where(storeProducts.ProductIds.Contains)];
                if (ids.Length == 0)
                {
                    return Array.Empty<GetProductsByIdsResponse>();
                }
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
        rows = [.. rows.Where(row => row.VendorId is Guid owner && owner != Guid.Empty
            && (selectedVendorIds.Count == 0 || selectedVendorIds.Contains(owner)))];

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
            Result<IReadOnlyList<ProductCardResponse>> stocked = await StorefrontStock.ApplyAsync(
                inventoryApi, request.StoreId, priced, cancellationToken);
            if (stocked.IsFailure)
            {
                return Result.Failure<IReadOnlyList<GetProductsByIdsResponse>>(stocked.Error);
            }

            priced = stocked.Value;
        }

        bool storeScoped = storefront.Value is not null;
        Guid[] alertVendorProductIds = storeScoped
            ? [.. priced.Select(CatalogStockAlert.EligibleVendorProductId).OfType<Guid>().Distinct()]
            : [];
        IReadOnlySet<Guid> pendingVendorProductIds = alertVendorProductIds.Length == 0
            ? new HashSet<Guid>()
            : await productStockAlerts.GetPendingVendorProductIdsAsync(
                request.UserId, request.CustomerId, request.StoreId, alertVendorProductIds, cancellationToken);

        var map = priced.ToDictionary(card => card.Id,
            card => GetProductsByIdsResponse.FromCard(
                card,
                storeScoped,
                storeScoped ? CatalogStockAlert.Resolve(card, pendingVendorProductIds) : ProductStockAlertState.NotApplicable));
        if (includeCatalogPreview && storefront.Value is { } previewStorefront)
        {
            var owners = rows.Where(row => !map.ContainsKey(row.Id) && row.VendorId.HasValue)
                .ToDictionary(row => row.Id, row => row.VendorId.GetValueOrDefault());
            IReadOnlyDictionary<Guid, ProductAccessRequestState> states = await CatalogVendorPreview.AccessStatesAsync(
                customerApi, pricingApi, previewStorefront, owners.Values, cancellationToken);
            foreach (ProductCardResponse card in composed)
            {
                if (owners.TryGetValue(card.Id, out Guid owner))
                {
                    map.Add(card.Id, GetProductsByIdsResponse.FromCard(CatalogVendorPreview.Card(card, owner))
                        with { AccessRequestState = states[owner] });
                }
            }
        }

        // Stable OrderBy: within each stock bucket, request-id order is kept.
        return ids.Where(map.ContainsKey)
            .Select(id => map[id])
            .OrderBy(card => StorefrontOrdering.StockGroup(card.InStock))
            .ToArray();
    }

}
