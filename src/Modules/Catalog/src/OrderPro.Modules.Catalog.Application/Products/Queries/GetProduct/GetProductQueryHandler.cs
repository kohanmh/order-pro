using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(
    IProductCardQueryRepository productCards,
    ICustomerStoreAccessApi customerApi,
    ICustomerDirectoryApi customerDirectory,
    IPricingVendorDirectoryApi pricingApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryAvailabilityApi inventoryApi,
    IProductStockAlertQueryRepository productStockAlerts,
    IStorageProvider storage,
    ILogger<GetProductQueryHandler> logger)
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

        IReadOnlyList<ProductCardRow> rows =
            await productCards.LoadActiveByIdsAsync([request.Id], cancellationToken: cancellationToken);
        if (rows.Count == 0 || rows[0].VendorId is not Guid vendorId || vendorId == Guid.Empty)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        if (!await CatalogStorefrontScope.AllowsProductAsync(productCards, request.Id, storefront.Value, cancellationToken))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(productCards, request.UserId, rows, storage, cancellationToken: cancellationToken);

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId,
            request.VisitorVendorBranchId,
            [request.Id],
            request.VisitorProductIds,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<GetProductItemResponse>(resolvedScope.Error);
        }

        StoreProductScope storeProducts = resolvedScope.Value;
        if (!storeProducts.ProductIds.Contains(request.Id))
        {
            IReadOnlyDictionary<Guid, ProductAccessRequestState> states = await CatalogVendorPreview.AccessStatesAsync(
                customerApi, customerDirectory, pricingApi, storefront.Value, [vendorId], cancellationToken);

            ProductCardResponse preview = composed[0] with
            {
                InStock = false,
                ListedVendorId = null,
                ListedPriceSource = StorefrontPriceSources.CatalogBasePrice
            };
            return GetProductItemResponse.From(
                preview,
                states[vendorId],
                vendor: await ResolveVendorAsync(vendorId, cancellationToken));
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

        Result<IReadOnlyList<ProductCardResponse>> stocked = await StorefrontStock.ApplyAsync(
            inventoryApi, request.StoreId, composed, cancellationToken);
        if (stocked.IsFailure)
        {
            return Result.Failure<GetProductItemResponse>(stocked.Error);
        }

        ProductCardResponse card = stocked.Value[0];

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
            await ResolveVendorAsync(displayVendorId, cancellationToken));
    }

    private async Task<ProductVendorSummaryResponse?> ResolveVendorAsync(
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (vendorId is not Guid id || id == Guid.Empty)
        {
            return null;
        }

        Result<IReadOnlyList<PricingVendorProfile>> result =
            await pricingApi.LookupVendorProfilesAsync([id], cancellationToken);
        if (result.IsFailure)
        {
            logger.LogWarning("Vendor profile lookup failed for {VendorId}: {ErrorCode}", id, result.Error.Code);
            return new ProductVendorSummaryResponse(id, string.Empty, null);
        }

        PricingVendorProfile? profile = result.Value.FirstOrDefault(item => item.Id == id);
        if (profile is null)
        {
            return new ProductVendorSummaryResponse(id, string.Empty, null);
        }

        return new ProductVendorSummaryResponse(profile.Id, profile.Name, profile.ImagePath);
    }
}
