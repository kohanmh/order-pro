using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IProductStockAlertRepository productStockAlerts,
    IStorageProvider storage)
    : IQueryHandler<GetProductQuery, GetProductItemResponse>
{
    public async Task<Result<GetProductItemResponse>> Handle(
        GetProductQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Id == Guid.Empty)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.InvalidProductId);
        }

        // Storefront detail is scoped. Missing customer/store must stay a 400, and must not
        // call pricing (a null Result used to become General.Null and HTTP 500).
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<GetProductItemResponse>(storefront.Error);
        }

        if (storefront.Value is null)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.StoreNotAllowed);
        }

        if (request.VisitorProductIds is not null && !request.VisitorProductIds.Contains(request.Id))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id], cancellationToken: cancellationToken);
        if (rows.Count == 0)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        Guid? vendorId = rows[0].VendorId;

        if (!await CatalogStorefrontScope.AllowsProductAsync(connection, request.Id, storefront.Value, cancellationToken))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken: cancellationToken);

        StoreProductScope storeProducts = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId,
            request.VisitorVendorBranchId,
            [request.Id],
            request.VisitorProductIds,
            cancellationToken);
        if (!storeProducts.ProductIds.Contains(request.Id))
        {
            ProductAccessRequestState accessRequestState = ProductAccessRequestState.ActivationRequired;
            if (vendorId is Guid ownerId && ownerId != Guid.Empty)
            {
                IReadOnlyDictionary<Guid, ProductAccessRequestState> states = await CatalogVendorPreview.AccessStatesAsync(
                    customerApi, pricingApi, storefront.Value, [ownerId], cancellationToken);
                accessRequestState = states[ownerId];
            }

            ProductCardResponse preview = composed[0] with
            {
                InStock = false,
                ListedVendorId = null,
                ListedPriceSource = StorefrontPriceSources.CatalogBasePrice
            };
            return GetProductItemResponse.From(
                preview,
                accessRequestState,
                vendor: await ResolveVendorAsync(pricingApi, vendorId, cancellationToken));
        }

        composed = await storefrontPricing.ApplyAsync(
            composed,
            storefront.Value,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            vendorId,
            quantities: null,
            cancellationToken);
        if (composed.Count == 0)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, bool> stock = await inventoryApi.GetPositiveStockMapAsync(
            request.StoreId,
            StoreBranchProductResolver.AvailabilityScopes(storeProducts, [request.Id]),
            cancellationToken);
        ProductCardResponse card = composed[0];
        HashSet<Guid> ambiguousProductIds = StorefrontStock.AmbiguousProductIds(storeProducts);
        bool? inStock = !ambiguousProductIds.Contains(card.Id) && !stock.ContainsKey(card.Id)
            ? null
            : await StorefrontStock.ForSelectedOfferAsync(
                inventoryApi, request.StoreId, card, stock, ambiguousProductIds, cancellationToken);
        card = card with { InStock = inStock };

        IReadOnlySet<Guid> pendingVendorProductIds = new HashSet<Guid>();
        if (CatalogStockAlert.EligibleVendorProductId(card) is Guid vendorProductId)
        {
            pendingVendorProductIds = await productStockAlerts.GetPendingVendorProductIdsAsync(
                request.UserId, request.CustomerId, request.StoreId, [vendorProductId], cancellationToken);
        }

        Guid? displayVendorId = card.ListedVendorId ?? vendorId;
        return GetProductItemResponse.From(
            card,
            ProductAccessRequestState.Active,
            CatalogStockAlert.Resolve(card, pendingVendorProductIds),
            await ResolveVendorAsync(pricingApi, displayVendorId, cancellationToken));
    }

    private static async Task<ProductVendorSummaryResponse?> ResolveVendorAsync(
        IPricingApi pricingApi,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (vendorId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        IReadOnlyList<PricingVendorProfile> profiles =
            await pricingApi.LookupVendorProfilesAsync([id], cancellationToken);
        PricingVendorProfile? profile = profiles.FirstOrDefault(item => item.Id == id);
        if (profile is null)
        {
            return new ProductVendorSummaryResponse(id, string.Empty, null);
        }

        return new ProductVendorSummaryResponse(profile.Id, profile.Name, profile.ImagePath);
    }
}
