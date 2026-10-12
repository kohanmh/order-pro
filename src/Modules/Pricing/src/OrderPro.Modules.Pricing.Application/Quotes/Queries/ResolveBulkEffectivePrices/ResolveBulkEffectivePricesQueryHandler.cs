using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

internal sealed class ResolveBulkEffectivePricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customersClient,
    ICatalogClient catalogClient,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveBulkEffectivePricesQuery, BulkEffectivePriceResponse>
{
    public async Task<Result<BulkEffectivePriceResponse>> Handle(
        ResolveBulkEffectivePricesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Items.Count is 0 or > 500)
        {
            return Result.Failure<BulkEffectivePriceResponse>(PricingErrors.BulkSizeInvalid);
        }

        var scopeCache = new Dictionary<(Guid? CustomerId, Guid? StoreId), Result>();
        foreach (ResolveEffectivePriceItem item in request.Items)
        {
            (Guid? CustomerId, Guid? StoreId) key = (item.CustomerId, item.StoreId);
            if (!scopeCache.TryGetValue(key, out Result scope))
            {
                scope = await customersClient.EnsurePricingScopeAsync(
                    item.CustomerId,
                    item.StoreId,
                    request.AccessToken,
                    cancellationToken);
                scopeCache[key] = scope;
            }

            if (scope.IsFailure)
            {
                return Result.Failure<BulkEffectivePriceResponse>(scope.Error);
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        Guid[] vendorProductIds = [.. request.Items.Select(x => x.VendorProductId).Distinct()];
        Dictionary<Guid, Guid> productByOffer = await LoadProductIdsAsync(connection, vendorProductIds);

        var values = new List<EffectivePriceResponse>();
        foreach (ResolveEffectivePriceItem item in request.Items)
        {
            DateTime atUtc = item.AtUtc ?? dateTimeProvider.UtcNow;
            EffectivePriceRow? row = await EffectivePriceSql.ResolveAsync(
                connection,
                item.VendorProductId,
                item.Quantity,
                item.CustomerId,
                item.StoreId,
                atUtc);

            if (row is not null)
            {
                values.Add(new EffectivePriceResponse(
                    row.VendorProductId,
                    row.Price,
                    row.UnitCost,
                    "vendor_price",
                    row.Id,
                    row.MinimumQuantity,
                    row.ValidFromUtc,
                    row.ValidUntilUtc));
                continue;
            }

            if (!productByOffer.TryGetValue(item.VendorProductId, out Guid productId))
            {
                continue;
            }

            decimal? basePrice = await BasePriceFallback.TryGetBasePriceAsync(
                catalogClient,
                productId,
                cancellationToken);

            if (basePrice is null)
            {
                continue;
            }

            values.Add(new EffectivePriceResponse(
                item.VendorProductId,
                basePrice.Value,
                0m,
                BasePriceFallback.Source,
                null,
                Math.Max(1, item.Quantity),
                null,
                null));
        }

        return new BulkEffectivePriceResponse(values);
    }

    private static async Task<Dictionary<Guid, Guid>> LoadProductIdsAsync(
        DbConnection connection,
        Guid[] vendorProductIds)
    {
        if (vendorProductIds.Length == 0)
        {
            return [];
        }

        IEnumerable<(Guid Id, Guid ProductId)> rows = await connection.QueryAsync<(Guid Id, Guid ProductId)>(
            """
            SELECT Id, ProductId
            FROM [pricing].VendorProducts
            WHERE Id IN @Ids
            """,
            new { Ids = vendorProductIds });

        return rows.ToDictionary(x => x.Id, x => x.ProductId);
    }
}
