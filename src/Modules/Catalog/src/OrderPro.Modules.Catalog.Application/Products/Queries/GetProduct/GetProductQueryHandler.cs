using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetProductQuery, ProductCardResponse>
{
    public async Task<Result<ProductCardResponse>> Handle(
        GetProductQuery request,
        CancellationToken cancellationToken)
    {
        // Storefront product detail needs an active customer+store; missing context used to
        // fall through into pricing/audience paths and surface as HTTP 500 to clients.
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.StoreUnavailable);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(storefront.Error);
        }

        if (storefront.Value is null)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.StoreUnavailable);
        }

        if (request.VisitorProductIds is not null && !request.VisitorProductIds.Contains(request.Id))
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.NotFound(request.Id));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id]);
        if (rows.Count == 0)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.NotFound(request.Id));
        }

        if (!await CatalogStorefrontScope.AllowsProductAsync(connection, request.Id, storefront.Value))
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.NotFound(request.Id));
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

        return composed[0];
    }
}
