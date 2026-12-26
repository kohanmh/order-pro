using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

internal sealed class GetVendorListPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICustomerStoreAccessApi customerApi,
    IFieldSalesApi fieldSalesApi)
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

        Result<(Guid? VisitorVendorBranchId, IReadOnlySet<Guid>? VisitorProductIds)> visitor =
            await VisitorPricingScope.ResolveFiltersAsync(
                request.IsVisitorSession,
                request.UserId,
                fieldSalesApi,
                cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<VendorListPriceResponse>>(visitor.Error);
        }

        (Guid? visitorVendorBranchId, IReadOnlySet<Guid>? visitorProductIds) = visitor.Value;

        Guid[] productIds =
        [
            .. items
                .Select(item => item.ProductId)
                .Distinct()
                .Where(id => visitorProductIds is null || visitorProductIds.Contains(id))
        ];
        if (productIds.Length == 0)
        {
            return Array.Empty<VendorListPriceResponse>();
        }

        bool selectedScope = request.SelectedOffers is not null;
        if (selectedScope && (request.CustomerId is not Guid selectedCustomerId || selectedCustomerId == Guid.Empty
            || request.StoreId is not Guid selectedStoreId || selectedStoreId == Guid.Empty
            || request.SelectedOffers!.Any(offer => offer.ProductId == Guid.Empty
                || offer.VendorId == Guid.Empty || offer.VendorBranchId == Guid.Empty
                || offer.VendorProductId == Guid.Empty || offer.Quantity <= 0)))
        {
            return Result.Failure<IReadOnlyList<VendorListPriceResponse>>(PricingErrors.InvalidPricingScope);
        }

        IReadOnlySet<Guid>? allowedBranchScope = request.AllowedVendorBranchIds;
        if (!selectedScope && request.StoreId is Guid scopedStoreId && scopedStoreId != Guid.Empty)
        {
            if (request.UserId != Guid.Empty)
            {
                if (request.CustomerId is not Guid scopedCustomerId || scopedCustomerId == Guid.Empty)
                {
                    return Result.Failure<IReadOnlyList<VendorListPriceResponse>>(
                        PricingErrors.InvalidPricingScope);
                }

                Result<IReadOnlyList<Guid>> assigned = await customerApi.GetOrderableVendorBranchIdsAsync(
                    request.UserId,
                    scopedCustomerId,
                    scopedStoreId,
                    delegated: request.IsVisitorSession,
                    cancellationToken: cancellationToken);
                if (assigned.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<VendorListPriceResponse>>(
                        PricingErrors.CustomerStoreAccessDenied);
                }

                HashSet<Guid> serverScope =
                [
                    .. assigned.Value
                        .Where(id => id != Guid.Empty)
                        .Distinct()
                ];
                allowedBranchScope = allowedBranchScope is null
                    ? serverScope
                    : [.. allowedBranchScope.Where(serverScope.Contains)];
            }
            else if (allowedBranchScope is null)
            {
                return Result.Failure<IReadOnlyList<VendorListPriceResponse>>(
                    PricingErrors.CustomerStoreAccessDenied);
            }
        }

        IEnumerable<Guid> requestedVendorBranchIds = allowedBranchScope is null
            ? Array.Empty<Guid>()
            : allowedBranchScope;
        Guid[] allowedVendorBranchIds =
        [
            .. requestedVendorBranchIds
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (allowedBranchScope is not null && allowedVendorBranchIds.Length == 0)
        {
            return Array.Empty<VendorListPriceResponse>();
        }

        DateTime atUtc = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        List<OfferRow> offers = [];
        if (selectedScope)
        {
            offers.AddRange(request.SelectedOffers!
                .Where(offer => productIds.Contains(offer.ProductId)
                    && (visitorVendorBranchId is null || offer.VendorBranchId == visitorVendorBranchId))
                .Distinct()
                .Select(offer => new OfferRow(offer.VendorProductId, offer.ProductId,
                    offer.MinimumQuantity, offer.VendorBranchId, offer.VendorId, offer.Quantity)));
        }
        else
        {
            // EffectiveQuantity is only set for preselected offers. The SQL branch
            // returns NULL so Dapper can bind the same OfferRow constructor.
            string sql =
                $"""
                    SELECT
                        vp.[Id]              AS {nameof(OfferRow.Id)},
                        vp.[ProductId]       AS {nameof(OfferRow.ProductId)},
                        vp.[MinimumQuantity] AS {nameof(OfferRow.MinimumQuantity)},
                        vp.[VendorBranchId]  AS {nameof(OfferRow.VendorBranchId)},
                        v.[Id]               AS {nameof(OfferRow.VendorId)},
                        CAST(NULL AS int)    AS {nameof(OfferRow.EffectiveQuantity)}
                    FROM [pricing].VendorProducts AS vp
                    INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
                    INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                    WHERE vp.[IsActive] = 1
                    AND vb.[IsActive] = 1
                    AND v.[IsActive] = 1
                    AND vp.[ProductId] IN @ProductIds
                    AND (@HasVendor = 0 OR v.[Id] = @VendorId)
                    AND (@HasVisitorBranch = 0 OR vp.[VendorBranchId] = @VisitorVendorBranchId)
                    AND (@HasAllowedBranches = 0 OR vp.[VendorBranchId] IN @AllowedVendorBranchIds)
                """;

            var parameters = new
            {
                ProductIds = productIds,
                HasVendor = request.VendorId is { } vendorId && vendorId != Guid.Empty ? 1 : 0,
                VendorId = request.VendorId ?? Guid.Empty,
                HasVisitorBranch = visitorVendorBranchId.HasValue ? 1 : 0,
                VisitorVendorBranchId = visitorVendorBranchId ?? Guid.Empty,
                HasAllowedBranches = allowedBranchScope is null ? 0 : 1,
                AllowedVendorBranchIds = allowedVendorBranchIds.Length == 0 ? [Guid.Empty] : allowedVendorBranchIds
            };

            List<OfferRow> newOffers = (await connection.QueryAsync<OfferRow>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();

            offers.AddRange(newOffers);
        }

        Guid? effectiveCustomerId = request.CustomerId is { } customer && customer != Guid.Empty ? customer : null;

        Guid? effectiveStoreId = request.StoreId is { } store && store != Guid.Empty ? store : null;

        var lookups = new List<EffectivePriceRequest>();
        foreach (VendorListPriceItem item in items)
        {
            foreach (OfferRow offer in offers)
            {
                if (offer.ProductId != item.ProductId)
                {
                    continue;
                }

                lookups.Add(
                    new EffectivePriceRequest(offer.Id, offer.EffectiveQuantity ?? Math.Max(item.Quantity, offer.MinimumQuantity ?? 1)));
            }
        }

        IReadOnlyList<EffectivePriceMatch> resolved = await EffectivePriceSql.ResolveManyAsync(
            connection,
            lookups,
            effectiveCustomerId,
            effectiveStoreId,
            atUtc,
            cancellationToken);

        var byOfferQuantity = resolved
            .GroupBy(row => (row.VendorProductId, row.Quantity))
            .ToDictionary(group => group.Key, group => group.First());

        var prices = new Dictionary<Guid, VendorListPriceResponse>();
        foreach (VendorListPriceItem item in items)
        {
            decimal? best = null;
            Guid bestVendor = Guid.Empty;
            Guid bestVendorBranch = Guid.Empty;
            Guid bestVendorProduct = Guid.Empty;
            Guid bestPrice = Guid.Empty;
            DateTime bestValidFromUtc = default;
            DateTime? bestValidUntilUtc = null;
            foreach (OfferRow offer in offers)
            {
                if (offer.ProductId != item.ProductId)
                {
                    continue;
                }

                int quantity = offer.EffectiveQuantity ?? Math.Max(item.Quantity, offer.MinimumQuantity ?? 1);
                if (!byOfferQuantity.TryGetValue((offer.Id, quantity), out EffectivePriceMatch? row))
                {
                    continue;
                }

                bool better = best is null
                    || row.Price < best.Value
                    || row.Price == best.Value && offer.VendorId.CompareTo(bestVendor) < 0
                    || row.Price == best.Value && offer.VendorId == bestVendor
                        && offer.VendorBranchId.CompareTo(bestVendorBranch) < 0
                    || row.Price == best.Value && offer.VendorId == bestVendor
                        && offer.VendorBranchId == bestVendorBranch
                        && offer.Id.CompareTo(bestVendorProduct) < 0;
                if (better)
                {
                    best = row.Price;
                    bestVendor = offer.VendorId;
                    bestVendorBranch = offer.VendorBranchId;
                    bestVendorProduct = offer.Id;
                    bestPrice = row.Id;
                    bestValidFromUtc = row.ValidFromUtc;
                    bestValidUntilUtc = row.ValidUntilUtc;
                }
            }

            if (best is decimal price
                && bestVendor != Guid.Empty
                && bestVendorBranch != Guid.Empty
                && bestVendorProduct != Guid.Empty)
            {
                prices[item.ProductId] = new VendorListPriceResponse(
                    item.ProductId,
                    price,
                    bestVendor,
                    bestVendorBranch,
                    bestVendorProduct,
                    bestPrice,
                    bestValidFromUtc,
                    bestValidUntilUtc);
            }
        }

        return prices.Values.ToArray();
    }

    private sealed record OfferRow(
        Guid Id,
        Guid ProductId,
        int? MinimumQuantity,
        Guid VendorBranchId,
        Guid VendorId,
        int? EffectiveQuantity = null);
}
