using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

internal sealed class GetWishlistQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetWishlistQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetWishlistQuery request,
        CancellationToken cancellationToken)
    {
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string wishSql =
            """
            SELECT ProductId
            FROM [catalog].WishlistItems
            WHERE UserId = @UserId
            ORDER BY CreatedAtUtc DESC;
            """;

        Guid[] ids = (await connection.QueryAsync<Guid>(wishSql, new { request.UserId })).AsList().ToArray();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);
        composed = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            composed,
            storefront.Value,
            request.CustomerId,
            cancellationToken);

        var visible = new List<ProductCardResponse>();
        foreach (Guid id in ids)
        {
            ProductCardResponse? card = composed.FirstOrDefault(x => x.Id == id);
            if (card is null)
            {
                continue;
            }

            if (!await CatalogStorefrontScope.AllowsProductAsync(connection, card.Id, storefront.Value))
            {
                continue;
            }

            visible.Add(card);
        }

        return visible.ToArray();
    }
}
