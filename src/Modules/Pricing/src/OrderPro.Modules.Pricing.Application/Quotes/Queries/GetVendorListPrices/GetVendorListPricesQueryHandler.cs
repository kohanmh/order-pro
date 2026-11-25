using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

internal sealed class GetVendorListPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetVendorListPricesQuery, IReadOnlyList<VendorListPriceResponse>>
{
    public async Task<Result<IReadOnlyList<VendorListPriceResponse>>> Handle(
        GetVendorListPricesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorListPriceItem> items = request.Items ?? [];
        if (items.Count is 0 or > 100
            || items.Any(item => item.ProductId == Guid.Empty || item.Quantity <= 0))
        {
            return items.Count == 0
                ? Array.Empty<VendorListPriceResponse>()
                : Result.Failure<IReadOnlyList<VendorListPriceResponse>>(PricingErrors.BulkSizeInvalid);
        }

        Guid[] productIds =
        [
            .. items
                .Select(item => item.ProductId)
                .Distinct()
                .Where(id => request.VisitorProductIds is null || request.VisitorProductIds.Contains(id))
        ];
        if (productIds.Length == 0)
        {
            return Array.Empty<VendorListPriceResponse>();
        }
        DateTime atUtc = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        List<OfferRow> offers = (await connection.QueryAsync<OfferRow>(
            """
            SELECT
                vp.Id,
                vp.ProductId,
                vp.MinimumQuantity,
                vp.VendorBranchId,
                v.Id AS VendorId
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
            WHERE vp.IsActive = 1
              AND vb.IsActive = 1
              AND v.IsActive = 1
              AND vp.ProductId IN @ProductIds
              AND (@HasVendor = 0 OR v.Id = @VendorId)
              AND (@HasVisitorBranch = 0 OR vp.VendorBranchId = @VisitorVendorBranchId)
            """,
            new
            {
                ProductIds = productIds,
                HasVendor = request.VendorId is { } vendorId && vendorId != Guid.Empty ? 1 : 0,
                VendorId = request.VendorId ?? Guid.Empty,
                HasVisitorBranch = request.VisitorVendorBranchId.HasValue ? 1 : 0,
                VisitorVendorBranchId = request.VisitorVendorBranchId ?? Guid.Empty
            })).AsList();

        Guid? customerId = request.CustomerId is { } customer && customer != Guid.Empty ? customer : null;
        Guid? storeId = request.StoreId is { } store && store != Guid.Empty ? store : null;
        var lookups = new List<EffectivePriceRequest>();
        foreach (VendorListPriceItem item in items)
        {
            foreach (OfferRow offer in offers)
            {
                if (offer.ProductId != item.ProductId)
                {
                    continue;
                }

                lookups.Add(new EffectivePriceRequest(
                    offer.Id,
                    Math.Max(item.Quantity, offer.MinimumQuantity ?? 1)));
            }
        }

        IReadOnlyList<EffectivePriceMatch> resolved = await EffectivePriceSql.ResolveManyAsync(
            connection,
            lookups,
            customerId,
            storeId,
            atUtc);
        var byOfferQuantity = resolved
            .GroupBy(row => (row.VendorProductId, row.Quantity))
            .ToDictionary(group => group.Key, group => group.First());

        var prices = new Dictionary<Guid, VendorListPriceResponse>();
        foreach (VendorListPriceItem item in items)
        {
            decimal? best = null;
            Guid bestVendor = Guid.Empty;
            foreach (OfferRow offer in offers)
            {
                if (offer.ProductId != item.ProductId)
                {
                    continue;
                }

                int quantity = Math.Max(item.Quantity, offer.MinimumQuantity ?? 1);
                if (!byOfferQuantity.TryGetValue((offer.Id, quantity), out EffectivePriceMatch? row))
                {
                    continue;
                }

                bool better = best is null
                    || row.Price < best.Value
                    || row.Price == best.Value && offer.VendorId.CompareTo(bestVendor) < 0;
                if (better)
                {
                    best = row.Price;
                    bestVendor = offer.VendorId;
                }
            }

            if (best is decimal price && bestVendor != Guid.Empty)
            {
                prices[item.ProductId] = new VendorListPriceResponse(item.ProductId, price, bestVendor);
            }
        }

        return prices.Values.ToArray();
    }

    private sealed record OfferRow(Guid Id, Guid ProductId, int? MinimumQuantity, Guid VendorBranchId, Guid VendorId);
}
