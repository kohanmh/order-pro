using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes;

internal sealed class ResolveVerifiedOfferQuotesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    ICatalogApi catalogApi,
    IFieldSalesApi fieldSalesApi,
    IDateTimeProvider clock)
    : IQueryHandler<ResolveVerifiedOfferQuotesQuery, VerifiedOfferQuotesResponse>
{
    public async Task<Result<VerifiedOfferQuotesResponse>> Handle(
        ResolveVerifiedOfferQuotesQuery request,
        CancellationToken cancellationToken)
    {
        VerifiedOfferRequest[] items = [.. request.Items.Distinct()];
        if (items.Length is 0 or > 500
            || items.Any(item => item.VendorProductId == Guid.Empty || item.Quantity <= 0)
            || request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.InvalidPricingScope);
        }

        Result<(Guid? VisitorVendorBranchId, IReadOnlySet<Guid>? VisitorProductIds)> visitor =
            await VisitorPricingScope.ResolveFiltersAsync(
                request.IsVisitorSession,
                request.UserId,
                fieldSalesApi,
                cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(visitor.Error);
        }

        (Guid? visitorVendorBranchId, IReadOnlySet<Guid>? visitorProductIds) = visitor.Value;

        Result<IReadOnlyList<CustomerOrderableBranch>> currentBranches = request.UserId == Guid.Empty
            ? await ResolveStoreBranchesAsync(request, cancellationToken)
            : await customerApi.GetOrderableBranchesAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                delegated: request.IsVisitorSession,
                cancellationToken: cancellationToken);
        if (currentBranches.IsFailure)
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(
                MapCustomerError(currentBranches.Error, PricingErrors.CustomerStoreAccessDenied));
        }

        if (currentBranches.Value.Any(branch => branch.VendorBranchId == Guid.Empty || branch.VendorId == Guid.Empty))
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.OrderableBranchVendorMappingMissing);
        }

        if (currentBranches.Value
            .GroupBy(branch => branch.VendorId)
            .Any(group => group.Select(branch => branch.VendorBranchId).Distinct().Skip(1).Any()))
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.OrderableBranchAmbiguous);
        }

        var vendorByBranch = currentBranches.Value
            .GroupBy(branch => branch.VendorBranchId)
            .ToDictionary(group => group.Key, group => group.Single().VendorId);
        HashSet<Guid> allowedBranches = [.. vendorByBranch.Keys];

        Guid[] offerIds = [.. items.Select(item => item.VendorProductId).Distinct()];
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string offerSql =
            $"""
            SELECT
                vp.[Id] AS {nameof(OfferRow.Id)},
                vp.[ProductId] AS {nameof(OfferRow.ProductId)},
                vp.[VendorBranchId] AS {nameof(OfferRow.VendorBranchId)},
                NULLIF(vp.[MinimumQuantity], 0) AS {nameof(OfferRow.MinimumQuantity)},
                vb.[VendorId] AS {nameof(OfferRow.VendorId)},
                vb.[Name] AS {nameof(OfferRow.VendorBranchName)},
                v.[Name] AS {nameof(OfferRow.VendorName)}
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].Vendors AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[Id] IN @OfferIds
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        var offers = (await connection.QueryAsync<OfferRow>(new CommandDefinition(
            offerSql, new { OfferIds = offerIds }, cancellationToken: cancellationToken)))
            .ToDictionary(offer => offer.Id);

        foreach (Guid offerId in offerIds)
        {
            if (!offers.TryGetValue(offerId, out OfferRow? offer))
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(VendorProductErrors.NotFound(offerId));
            }

            if (!allowedBranches.Contains(offer.VendorBranchId)
                || !vendorByBranch.TryGetValue(offer.VendorBranchId, out Guid mappedVendorId)
                || mappedVendorId != offer.VendorId)
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.CustomerStoreAccessDenied);
            }

            if (visitorVendorBranchId is Guid visitorBranch
                && offer.VendorBranchId != visitorBranch)
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.VisitorBranchAccessDenied);
            }

            if (visitorProductIds is not null
                && !visitorProductIds.Contains(offer.ProductId))
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.VisitorProductAccessDenied);
            }
        }

        // Catalog owner check (batched): offers under a non-owner vendor are denied.
        Guid[] offerProductIds = [.. offers.Values.Select(offer => offer.ProductId).Distinct()];
        Result<IReadOnlyList<CatalogProductLookupItem>> ownerLookup =
            await catalogApi.LookupProductsResultAsync(offerProductIds, cancellationToken);
        if (ownerLookup.IsFailure)
        {
            return Result.Failure<VerifiedOfferQuotesResponse>(ownerLookup.Error);
        }

        IReadOnlyList<CatalogProductLookupItem> ownerProducts = ownerLookup.Value;
        var ownerByProduct = ownerProducts
            .Where(product => product.IsActive)
            .GroupBy(product => product.Id)
            .ToDictionary(group => group.Key, group => group.First().VendorId);
        foreach (OfferRow offer in offers.Values)
        {
            if (ownerByProduct.GetValueOrDefault(offer.ProductId) is not Guid ownerId
                || ownerId == Guid.Empty
                || ownerId != offer.VendorId)
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.CustomerStoreAccessDenied);
            }
        }

        DateTime atUtc = request.AtUtc ?? clock.UtcNow;
        IReadOnlyList<EffectivePriceMatch> prices = await EffectivePriceSql.ResolveManyAsync(
            connection,
            [.. items.Select(item => new EffectivePriceRequest(item.VendorProductId, item.Quantity))],
            request.CustomerId,
            request.StoreId,
            atUtc,
            cancellationToken);
        var pricesByRequest = prices.ToDictionary(
            price => new VerifiedOfferRequest(price.VendorProductId, price.Quantity));

        Guid[] branchIds = [.. offers.Values.Select(offer => offer.VendorBranchId).Distinct()];
        const string restrictionSql =
            $"""
            SELECT
                [VendorBranchId] AS {nameof(RestrictionRow.VendorBranchId)},
                [Kind] AS {nameof(RestrictionRow.Kind)},
                [MethodId] AS {nameof(RestrictionRow.MethodId)}
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE [VendorBranchId] IN @BranchIds
            """;
        List<RestrictionRow> restrictions = (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(
            restrictionSql,
            new { BranchIds = branchIds },
            cancellationToken: cancellationToken))).AsList();

        // The owner lookup above already carries BasePrice (same lightweight
        // products/lookup semantics), so missing-price fallback reuses it
        // instead of issuing a second Catalog lookup.
        var catalogById = ownerProducts
            .GroupBy(product => product.Id)
            .ToDictionary(group => group.Key, group => group.First());

        var results = new List<VerifiedOfferResult>(items.Length);
        foreach (VerifiedOfferRequest item in items)
        {
            OfferRow offer = offers[item.VendorProductId];
            pricesByRequest.TryGetValue(item, out EffectivePriceMatch? price);
            if (price is null
                && (!catalogById.TryGetValue(offer.ProductId, out CatalogProductLookupItem? product)
                    || product.BasePrice <= 0))
            {
                return Result.Failure<VerifiedOfferQuotesResponse>(PricingErrors.PriceNotFound);
            }

            decimal sellPrice = price?.Price ?? catalogById[offer.ProductId].BasePrice;
            Guid[] payments = Methods(restrictions, offer.VendorBranchId, nameof(BranchMethodKind.Payment));
            Guid[] deliveries = Methods(restrictions, offer.VendorBranchId, nameof(BranchMethodKind.Delivery));
            results.Add(new VerifiedOfferResult(item.Quantity, new VerifiedOfferQuoteResponse(
                offer.Id,
                offer.ProductId,
                offer.VendorId,
                offer.VendorBranchId,
                price?.Id ?? Guid.Empty,
                sellPrice,
                price?.UnitCost ?? 0m,
                price is null ? BasePriceFallback.Source : "vendor_price",
                price is null ? $"base-price:{offer.ProductId}" : $"vendor-price:{price.Id}",
                offer.VendorName,
                offer.VendorBranchName,
                "IRR",
                atUtc,
                price?.ValidFromUtc ?? BasePriceFallback.StableValidFromUtc,
                price?.ValidUntilUtc,
                offer.MinimumQuantity,
                payments.Length == 0 ? null : payments,
                deliveries.Length == 0 ? null : deliveries)));
        }

        return new VerifiedOfferQuotesResponse(results);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(row => row.VendorBranchId == branchId && row.Kind == kind)
            .Select(row => row.MethodId).OrderBy(id => id)];

    private async Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ResolveStoreBranchesAsync(
        ResolveVerifiedOfferQuotesQuery request,
        CancellationToken cancellationToken)
    {
        Result scope = await customerApi.EnsurePricingScopeAsync(
            request.CustomerId,
            request.StoreId,
            request.UserId,
            cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(scope.Error);
        }

        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(request.StoreId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(mappings.Error);
        }

        return mappings.Value
            .Select(branch => new CustomerOrderableBranch(branch.VendorBranchId, branch.VendorId))
            .ToArray();
    }

    private static Error MapCustomerError(Error source, Error fallback)
    {
        if (source.Code.Contains("OrderableBranchAmbiguous", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchAmbiguous;
        }

        if (source.Code.Contains("OrderableBranchVendorMappingMissing", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchVendorMappingMissing;
        }

        return source.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
            ? PricingErrors.InvalidPricingScope
            : fallback;
    }

    private sealed record OfferRow(
        Guid Id,
        Guid ProductId,
        Guid VendorBranchId,
        int? MinimumQuantity,
        Guid VendorId,
        string VendorBranchName,
        string VendorName);

    private sealed record RestrictionRow(Guid VendorBranchId, string Kind, Guid MethodId);
}
