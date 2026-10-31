using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

internal sealed class GetProductsByIdsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetProductsByIdsQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductsByIdsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> requested = request.ProductIds ?? [];
        if (requested.Count > 500 || requested.Any(x => x == Guid.Empty))
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.InvalidProductIds);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            audienceLookup,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return Array.Empty<ProductCardResponse>();
        }

        Guid[] ids = IdentifierNormalizer.DistinctPreserve(requested);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);

        var visible = new List<ProductCardResponse>(composed.Count);
        foreach (ProductCardResponse card in composed)
        {
            if (await CatalogStorefrontScope.AllowsProductAsync(connection, card.Id, storefront.Value))
            {
                visible.Add(card);
            }
        }

        IReadOnlyList<ProductCardResponse> priced = await ProductCardVendorPrices.ApplyAsync(
            vendorListPrices,
            visible,
            vendorId: null,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        priced = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            priced,
            storefront.Value,
            request.CustomerId,
            vendorId: null,
            cancellationToken);

        var map = priced.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey).Select(x => map[x]).ToArray();
    }
}
