using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

internal sealed class ResolveBulkEffectivePricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerStoreAccessApi customerApi,
    ICatalogApi catalogApi,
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
                Result customerScope = await customerApi.EnsurePricingScopeAsync(
                    item.CustomerId,
                    item.StoreId,
                    request.UserId,
                    cancellationToken);
                scope = customerScope.IsFailure
                    ? Result.Failure(PricingErrors.InvalidPricingScope)
                    : customerScope;
                scopeCache[key] = scope;
            }

            if (scope.IsFailure)
            {
                return Result.Failure<BulkEffectivePriceResponse>(scope.Error);
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[] vendorProductIds = [.. request.Items.Select(x => x.VendorProductId).Distinct()];
        Dictionary<Guid, Guid> productByOffer = await LoadProductIdsAsync(connection, vendorProductIds, cancellationToken);

        // Group by identical pricing scope + effective instant and resolve each
        // group with one OPENJSON query instead of one SQL round-trip per row.
        (ResolveEffectivePriceItem Item, DateTime AtUtc)[] effective =
        [
            .. request.Items.Select(item => (item, item.AtUtc ?? dateTimeProvider.UtcNow))
        ];
        var priceByKey = new Dictionary<(Guid VendorProductId, int Quantity, Guid? CustomerId, Guid? StoreId, DateTime AtUtc), EffectivePriceMatch>();
        foreach (IGrouping<(Guid? CustomerId, Guid? StoreId, DateTime AtUtc), (ResolveEffectivePriceItem Item, DateTime AtUtc)> group in
                 effective.GroupBy(entry => (entry.Item.CustomerId, entry.Item.StoreId, entry.AtUtc)))
        {
            IReadOnlyList<EffectivePriceMatch> matches = await EffectivePriceSql.ResolveManyAsync(
                connection,
                [.. group.Select(entry => new EffectivePriceRequest(entry.Item.VendorProductId, entry.Item.Quantity))],
                group.Key.CustomerId,
                group.Key.StoreId,
                group.Key.AtUtc,
                cancellationToken);
            foreach (EffectivePriceMatch match in matches)
            {
                priceByKey[(match.VendorProductId, match.Quantity, group.Key.CustomerId, group.Key.StoreId, group.Key.AtUtc)] = match;
            }
        }

        // One batched lightweight Catalog lookup for every missing base price.
        Guid[] missingProductIds =
        [
            .. effective
                .Where(entry => !priceByKey.ContainsKey((entry.Item.VendorProductId, entry.Item.Quantity, entry.Item.CustomerId, entry.Item.StoreId, entry.AtUtc)))
                .Where(entry => productByOffer.ContainsKey(entry.Item.VendorProductId))
                .Select(entry => productByOffer[entry.Item.VendorProductId])
                .Distinct()
        ];
        IReadOnlyList<CatalogProductLookupItem> catalogProducts = missingProductIds.Length == 0
            ? []
            : await catalogApi.LookupProductsAsync(missingProductIds, cancellationToken);
        var basePriceByProduct = catalogProducts
            .Where(product => product.BasePrice > 0)
            .GroupBy(product => product.Id)
            .ToDictionary(group => group.Key, group => group.First().BasePrice);

        var values = new List<EffectivePriceResponse>();
        foreach ((ResolveEffectivePriceItem item, DateTime atUtc) in effective)
        {
            if (priceByKey.TryGetValue(
                    (item.VendorProductId, item.Quantity, item.CustomerId, item.StoreId, atUtc),
                    out EffectivePriceMatch? row))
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

            if (!basePriceByProduct.TryGetValue(productId, out decimal basePrice))
            {
                continue;
            }

            values.Add(new EffectivePriceResponse(
                item.VendorProductId,
                basePrice,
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
        Guid[] vendorProductIds,
        CancellationToken cancellationToken)
    {
        if (vendorProductIds.Length == 0)
        {
            return [];
        }
        string sql = """
            SELECT 
                [Id], 
                [ProductId]
            FROM [pricing].VendorProducts
            WHERE [Id] IN @Ids
            """;
        IEnumerable<(Guid Id, Guid ProductId)> rows = await connection.QueryAsync<(Guid Id, Guid ProductId)>(
            new CommandDefinition(sql, new { Ids = vendorProductIds }, cancellationToken: cancellationToken));

        return rows.ToDictionary(x => x.Id, x => x.ProductId);
    }
}
