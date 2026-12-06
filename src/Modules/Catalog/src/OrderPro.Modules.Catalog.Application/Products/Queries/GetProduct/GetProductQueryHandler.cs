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

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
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

        StoreProductScope storeProducts = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            request.VendorId,
            request.VisitorVendorBranchId,
            [request.Id],
            request.VisitorProductIds,
            cancellationToken);
        if (!storeProducts.ProductIds.Contains(request.Id))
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

        if (!await CatalogStorefrontScope.AllowsProductAsync(connection, request.Id, storefront.Value, cancellationToken))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken: cancellationToken);
        if (composed.Count == 0)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        composed = await storefrontPricing.ApplyAsync(
            composed,
            storefront.Value,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            request.VendorId,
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
        bool inStock = stock.TryGetValue(request.Id, out bool available) && available;

        ProductCardResponse card = composed[0] with { InStock = inStock };
        ProductStockAlertState? stockAlertState = null;
        if (card.InStock == false
            && card.ListedVendorProductId is Guid vendorProductId
            && vendorProductId != Guid.Empty)
        {
            IReadOnlySet<Guid> pendingAlertVendorProductIds = await productStockAlerts.GetPendingVendorProductIdsAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                [vendorProductId],
                cancellationToken);

            stockAlertState = pendingAlertVendorProductIds.Contains(vendorProductId)
                ? ProductStockAlertState.RequestRegistered
                : ProductStockAlertState.NotifyWhenAvailable;
        }

        return GetProductItemResponse.From(card, ProductAccessRequestState.Active, stockAlertState);
    }
}
