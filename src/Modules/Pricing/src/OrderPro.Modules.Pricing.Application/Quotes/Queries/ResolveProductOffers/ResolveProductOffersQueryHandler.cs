using System.Text.Json;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

internal sealed class ResolveProductOffersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    ICatalogApi catalogApi,
    IFieldSalesApi fieldSalesApi,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveProductOffersQuery, ResolvedProductOffersResponse>
{
    public async Task<Result<ResolvedProductOffersResponse>> Handle(
        ResolveProductOffersQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500
            || request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
        {
            return Result.Failure<ResolvedProductOffersResponse>(PricingErrors.ProductOfferRequestInvalid);
        }

        Result<(Guid? VisitorVendorBranchId, IReadOnlySet<Guid>? VisitorProductIds)> visitor =
            await VisitorPricingScope.ResolveFiltersAsync(
                request.IsVisitorSession,
                request.UserId,
                fieldSalesApi,
                cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<ResolvedProductOffersResponse>(visitor.Error);
        }

        (Guid? visitorVendorBranchId, IReadOnlySet<Guid>? visitorProductIds) = visitor.Value;

        Guid[] productIds = [.. request.Lines.Select(x => x.ProductId).Distinct()];
        Guid[] queryProductIds = visitorProductIds is null
            ? productIds
            : [.. productIds.Where(visitorProductIds.Contains)];

        // Owners first (batched): ProductId -> Catalog.Product.VendorId.
        Result<IReadOnlyList<CatalogProductLookupItem>> catalogLookup =
            await catalogApi.LookupProductsResultAsync(productIds, cancellationToken);
        if (catalogLookup.IsFailure)
        {
            return Result.Failure<ResolvedProductOffersResponse>(catalogLookup.Error);
        }

        IReadOnlyList<CatalogProductLookupItem> catalogLookups = catalogLookup.Value;

        var catalogById = catalogLookups
            .Where(x => x.Id != Guid.Empty)
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var ownerByProduct = catalogLookups
            .Where(x => x.Id != Guid.Empty && x.IsActive && x.VendorId is Guid vendorId && vendorId != Guid.Empty)
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => g.First().VendorId!.Value);
        var basePrices = catalogById.ToDictionary(x => x.Key, x => x.Value.BasePrice);

        Result<IReadOnlyList<CustomerOrderableBranch>> branchesResult =
            await ResolveOrderableBranchesAsync(request, cancellationToken);
        if (branchesResult.IsFailure)
        {
            return Result.Failure<ResolvedProductOffersResponse>(branchesResult.Error);
        }

        // A payload without the vendor per branch cannot prove the owner scope.
        // Never guess the mapping or fall back to branch-id-only scoping.
        if (branchesResult.Value.Any(branch => branch.VendorBranchId == Guid.Empty || branch.VendorId == Guid.Empty))
        {
            return Result.Failure<ResolvedProductOffersResponse>(PricingErrors.OrderableBranchVendorMappingMissing);
        }

        // (StoreId, VendorId) -> VendorBranchId is unique. Ambiguity is not a purchase grant.
        if (branchesResult.Value
            .Where(branch => branch.VendorId != Guid.Empty && branch.VendorBranchId != Guid.Empty)
            .GroupBy(branch => branch.VendorId)
            .Any(group => group.Select(branch => branch.VendorBranchId).Distinct().Skip(1).Any()))
        {
            return Result.Failure<ResolvedProductOffersResponse>(PricingErrors.OrderableBranchAmbiguous);
        }

        var branchByVendor = branchesResult.Value
            .Where(branch => branch.VendorId != Guid.Empty && branch.VendorBranchId != Guid.Empty)
            .GroupBy(branch => branch.VendorId)
            .ToDictionary(group => group.Key, group => group.Single().VendorBranchId);

        var scopeByProduct = new Dictionary<Guid, OfferScopePair>();
        var skipReasonByProduct = new Dictionary<Guid, string>();
        foreach (Guid productId in queryProductIds)
        {
            if (catalogById.TryGetValue(productId, out CatalogProductLookupItem? known)
                && known is { IsActive: false })
            {
                skipReasonByProduct[productId] = "product_inactive";
                continue;
            }

            if (!ownerByProduct.TryGetValue(productId, out Guid ownerVendorId))
            {
                skipReasonByProduct[productId] = "product_owner_missing";
                continue;
            }

            if (visitorVendorBranchId is Guid visitorBranchId)
            {
                bool visitorMatchesOwner = branchesResult.Value.Any(branch =>
                    branch.VendorBranchId == visitorBranchId && branch.VendorId == ownerVendorId);
                if (!visitorMatchesOwner)
                {
                    skipReasonByProduct[productId] = "no_store_vendor_branch";
                    continue;
                }

                scopeByProduct[productId] = new OfferScopePair(productId, visitorBranchId, ownerVendorId);
                continue;
            }

            if (!branchByVendor.TryGetValue(ownerVendorId, out Guid branchId))
            {
                skipReasonByProduct[productId] = "no_store_vendor_branch";
                continue;
            }

            scopeByProduct[productId] = new OfferScopePair(productId, branchId, ownerVendorId);
        }

        DateTime atUtc = dateTimeProvider.UtcNow;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        List<OfferRow> offers = [];
        OfferScopePair[] pairs = [.. scopeByProduct.Values.OrderBy(pair => pair.ProductId)];
        if (pairs.Length > 0)
        {
            offers = (await connection.QueryAsync<OfferRow>(new CommandDefinition(
                """
                SELECT
                    vp.Id,
                    vp.ProductId,
                    vp.VendorBranchId,
                    NULLIF(vp.MinimumQuantity, 0) AS MinimumQuantity,
                    vb.VendorId,
                    vb.Name AS VendorBranchName,
                    v.Name AS VendorName
                FROM OPENJSON(@Pairs)
                WITH (
                    ProductId uniqueidentifier '$.ProductId',
                    VendorBranchId uniqueidentifier '$.VendorBranchId',
                    VendorId uniqueidentifier '$.VendorId'
                ) AS pair
                INNER JOIN [pricing].VendorProducts AS vp
                    ON vp.ProductId = pair.ProductId
                    AND vp.VendorBranchId = pair.VendorBranchId
                INNER JOIN [pricing].VendorBranches AS vb
                    ON vb.Id = vp.VendorBranchId
                    AND vb.VendorId = pair.VendorId
                INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                WHERE vp.IsActive = 1
                  AND vb.IsActive = 1
                  AND v.IsActive = 1
                """,
                new { Pairs = JsonSerializer.Serialize(pairs) }, cancellationToken: cancellationToken))).AsList();
        }

        List<RestrictionRow> restrictions = [];
        if (offers.Count > 0)
        {
            string sql =
                """
                SELECT 
                    [VendorBranchId],
                    [Kind], 
                    [MethodId]
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE [VendorBranchId] IN @Ids
                """;

            var parameters = new { Ids = offers.Select(x => x.VendorBranchId).Distinct().ToArray() };

            restrictions = (await connection.QueryAsync<RestrictionRow>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();
        }

        EffectivePriceRequest[] priceRequests = [.. request.Lines
            .Where(line => visitorProductIds is null || visitorProductIds.Contains(line.ProductId))
            .SelectMany(line => offers
                .Where(offer => offer.ProductId == line.ProductId)
                .Select(offer => new EffectivePriceRequest(
                    offer.Id,
                    Math.Max(line.Quantity,
                        offer.MinimumQuantity
                        ?? catalogById.GetValueOrDefault(offer.ProductId)?.MinOrderQuantity
                        ?? 1))))
            .Distinct()];
        IReadOnlyList<EffectivePriceMatch> matchedPrices = await EffectivePriceSql.ResolveManyAsync(
            connection,
            priceRequests,
            request.CustomerId,
            request.StoreId,
            atUtc,
            cancellationToken);
        var priceByRequest = matchedPrices
            .GroupBy(price => new EffectivePriceRequest(price.VendorProductId, price.Quantity))
            .ToDictionary(group => group.Key, group => group.First());

        var output = new List<ResolvedProductOfferResponse>();
        foreach (ProductOfferLineRequest line in request.Lines)
        {
            if (visitorProductIds is not null && !visitorProductIds.Contains(line.ProductId))
            {
                output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, null, "visitor_product_access_denied"));
                continue;
            }

            OfferRow[] productOffers = [.. offers.Where(x => x.ProductId == line.ProductId)];
            if (productOffers.Length > 1)
            {
                output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, null, "offer_ambiguous"));
                continue;
            }

            var candidates = new List<(OfferRow Offer, decimal SellPrice, decimal UnitCost, Guid PriceId, string Source, string Reference, DateTime ValidFrom, DateTime? ValidUntil)>();
            foreach (OfferRow offer in productOffers)
            {
                int effectiveMinimum = offer.MinimumQuantity
                    ?? catalogById.GetValueOrDefault(offer.ProductId)?.MinOrderQuantity
                    ?? 1;
                priceByRequest.TryGetValue(
                    new EffectivePriceRequest(offer.Id, Math.Max(line.Quantity, effectiveMinimum)),
                    out EffectivePriceMatch? price);

                if (price is not null)
                {
                    candidates.Add((
                        offer,
                        price.Price,
                        price.UnitCost,
                        price.Id,
                        "vendor_price",
                        $"vendor-price:{price.Id}",
                        price.ValidFromUtc,
                        price.ValidUntilUtc));
                    continue;
                }

                if (!basePrices.TryGetValue(offer.ProductId, out decimal basePrice) || basePrice <= 0)
                {
                    continue;
                }

                candidates.Add((
                    offer,
                    basePrice,
                    0m,
                    Guid.Empty,
                    BasePriceFallback.Source,
                    $"base-price:{offer.ProductId}",
                    BasePriceFallback.StableValidFromUtc,
                    null));
            }

            (OfferRow Offer, decimal SellPrice, decimal UnitCost, Guid PriceId, string Source, string Reference, DateTime ValidFrom, DateTime? ValidUntil) selected =
                candidates
                    .OrderBy(x => x.SellPrice)
                    .ThenBy(x => x.Offer.MinimumQuantity
                        ?? catalogById.GetValueOrDefault(x.Offer.ProductId)?.MinOrderQuantity
                        ?? 1)
                    .ThenBy(x => x.Offer.VendorBranchId)
                    .ThenBy(x => x.Offer.Id)
                    .FirstOrDefault();

            if (selected.Offer is null)
            {
                string skipReason = "offer_unavailable";
                if (skipReasonByProduct.TryGetValue(line.ProductId, out string? scopedReason))
                {
                    skipReason = scopedReason;
                }
                else if (branchesResult.Value.Count == 0)
                {
                    skipReason = "no_orderable_branches";
                }
                else if (offers.All(offer => offer.ProductId != line.ProductId))
                {
                    skipReason = "no_vendor_product";
                }

                output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, null, skipReason));
                continue;
            }

            Guid[] payments = Methods(restrictions, selected.Offer.VendorBranchId, nameof(BranchMethodKind.Payment));
            Guid[] deliveries = Methods(restrictions, selected.Offer.VendorBranchId, nameof(BranchMethodKind.Delivery));
            catalogById.TryGetValue(selected.Offer.ProductId, out CatalogProductLookupItem? catalogProduct);
            OfferPriceResponse displayPrice = OfferPriceBreakdown.FromListed(
                selected.SellPrice,
                catalogProduct);

            VerifiedOfferQuoteResponse quote = new(
                selected.Offer.Id,
                selected.Offer.ProductId,
                selected.Offer.VendorId,
                selected.Offer.VendorBranchId,
                selected.PriceId,
                selected.SellPrice,
                selected.UnitCost,
                selected.Source,
                selected.Reference,
                selected.Offer.VendorName,
                selected.Offer.VendorBranchName,
                "IRR",
                atUtc,
                selected.ValidFrom,
                selected.ValidUntil,
                selected.Offer.MinimumQuantity,
                payments.Length == 0 ? null : payments,
                deliveries.Length == 0 ? null : deliveries,
                displayPrice);

            output.Add(new ResolvedProductOfferResponse(line.ProductId, line.Quantity, quote, null));
        }

        return new ResolvedProductOffersResponse(output);
    }

    private async Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ResolveOrderableBranchesAsync(
        ResolveProductOffersQuery request,
        CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            Result scope = await customerApi.EnsurePricingScopeAsync(
                request.CustomerId,
                request.StoreId,
                request.UserId,
                cancellationToken);
            if (scope.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                    MapCustomerError(scope.Error, PricingErrors.InvalidPricingScope));
            }

            Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
                await customerApi.GetStoreVendorBranchesAsync(request.StoreId, cancellationToken);
            if (mappings.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                    MapCustomerError(mappings.Error, PricingErrors.InvalidPricingScope));
            }

            return mappings.Value
                .Where(branch => branch.VendorBranchId != Guid.Empty && branch.VendorId != Guid.Empty)
                .Select(branch => new CustomerOrderableBranch(branch.VendorBranchId, branch.VendorId))
                .ToArray();
        }

        Result<IReadOnlyList<CustomerOrderableBranch>> branches = await customerApi.GetOrderableBranchesAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            delegated: request.IsVisitorSession,
            cancellationToken: cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                MapCustomerError(branches.Error, PricingErrors.CustomerStoreAccessDenied));
        }

        return branches;
    }

    private static Error MapCustomerError(Error source, Error fallback)
    {
        if (source.Code.Contains("OrderableBranchVendorMappingMissing", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchVendorMappingMissing;
        }

        if (source.Code.Contains("OrderableBranchAmbiguous", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchAmbiguous;
        }

        return source.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
            ? PricingErrors.InvalidPricingScope
            : fallback;
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId).OrderBy(x => x)];

    private sealed record OfferScopePair(Guid ProductId, Guid VendorBranchId, Guid VendorId);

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
