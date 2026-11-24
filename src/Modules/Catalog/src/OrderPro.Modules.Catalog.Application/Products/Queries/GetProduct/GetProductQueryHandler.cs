using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetProductQuery, GetProductItemResponse>
{
    public async Task<Result<GetProductItemResponse>> Handle(
        GetProductQuery request,
        CancellationToken cancellationToken)
    {
        // Storefront detail is scoped. Missing customer/store must stay a 400, and must not
        // call pricing (a null Result used to become General.Null and HTTP 500).
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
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

        StoreProductScope storeProducts = await StoreBranchProductResolver.ResolveAsync(
            customerApi,
            pricingApi,
            request.StoreId,
            request.VendorId,
            cancellationToken);
        if (!storeProducts.ProductIds.Contains(request.Id))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id]);
        if (rows.Count == 0)
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        if (!await CatalogStorefrontScope.AllowsProductAsync(connection, request.Id, storefront.Value))
        {
            return Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);
        composed = await ProductCardVendorPrices.ApplyAsync(
            vendorListPrices,
            composed,
            request.VendorId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        composed = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            composed,
            storefront.Value,
            request.CustomerId,
            request.VendorId,
            cancellationToken);

        Result<IReadOnlyDictionary<Guid, bool>> stock = await audienceLookup.GetPositiveStockMapAsync(
            request.StoreId,
            StoreBranchProductResolver.AvailabilityScopes(storeProducts, [request.Id]),
            cancellationToken);
        bool? inStock = stock.IsSuccess && stock.Value.TryGetValue(request.Id, out bool available)
            ? available
            : null;

        return GetProductItemResponse.From(composed[0] with { InStock = inStock });
    }
}
