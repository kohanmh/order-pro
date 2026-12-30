using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Pricing;

/// <summary>
/// Maps <see cref="IPricingOfferApi"/> resolve results into assistant pricing DTOs.
/// </summary>
internal static class AssistantPricingQueries
{
    internal static Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
        IPricingOfferApi pricing,
        string accessToken,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<AssistantProductHit> products,
        CancellationToken cancellationToken) =>
        ApplyOffersAsync(
            pricing,
            accessToken,
            customerId,
            storeId,
            userId,
            products,
            quantities: null,
            cancellationToken);

    /// <summary>
    /// Resolves offers for the requested base quantities. Missing map entries default to 1.
    /// </summary>
    internal static async Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
        IPricingOfferApi pricing,
        string accessToken,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<AssistantProductHit> products,
        IReadOnlyDictionary<Guid, int>? quantities,
        CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return products;
        }

        Result<IReadOnlyList<PricingResolvedProductOffer>> resolved = await ResolveAsync(
            pricing,
            accessToken,
            customerId,
            storeId,
            userId,
            [
                .. products.Select(item =>
                {
                    int quantity = 1;
                    if (quantities is not null
                        && quantities.TryGetValue(item.ProductId, out int requested)
                        && requested > 0)
                    {
                        quantity = requested;
                    }

                    return new PricingProductOfferLine(item.ProductId, quantity);
                })
            ],
            cancellationToken);
        if (resolved.IsFailure)
        {
            return WithSkipReason(products, SkipReason(resolved.Error));
        }

        return Merge(products, resolved.Value);
    }

    internal static async Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
        IPricingOfferApi pricing,
        string accessToken,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        Result<IReadOnlyList<PricingResolvedProductOffer>> resolved = await ResolveAsync(
            pricing,
            accessToken,
            customerId,
            storeId,
            userId,
            [.. lines.Select(line => new PricingProductOfferLine(line.ProductId, line.Quantity))],
            cancellationToken);
        if (resolved.IsFailure)
        {
            string skip = SkipReason(resolved.Error);
            return [.. lines.Select(line => new AssistantResolvedOffer(
                line.ProductId,
                line.Quantity,
                null,
                null,
                skip))];
        }

        var byProduct = resolved.Value.ToDictionary(item => item.ProductId);
        return [.. lines.Select(line =>
        {
            if (!byProduct.TryGetValue(line.ProductId, out PricingResolvedProductOffer? row))
            {
                return new AssistantResolvedOffer(line.ProductId, line.Quantity, null, null, "offer_unavailable");
            }

            string? skip = row.SkipReason;
            if (string.IsNullOrWhiteSpace(skip) && row.Offer is null)
            {
                skip = "offer_unavailable";
            }

            Guid? vendorProductId = row.Offer is null || row.Offer.VendorProductId == Guid.Empty
                ? null
                : row.Offer.VendorProductId;
            return new AssistantResolvedOffer(
                line.ProductId,
                line.Quantity,
                row.Offer?.VendorBranchId,
                vendorProductId,
                skip);
        })];
    }

    internal static IReadOnlyList<AssistantProductHit> Merge(
        IReadOnlyList<AssistantProductHit> products,
        IReadOnlyList<PricingResolvedProductOffer> offers)
    {
        if (products.Count == 0 || offers.Count == 0)
        {
            return products;
        }

        var byProduct = offers.ToDictionary(item => item.ProductId);
        return [.. products.Select(product =>
        {
            if (!byProduct.TryGetValue(product.ProductId, out PricingResolvedProductOffer? row))
            {
                return product;
            }

            if (row.Offer is null)
            {
                return product with { SkipReason = row.SkipReason ?? product.SkipReason };
            }

            Guid? vendorProductId = row.Offer.VendorProductId == Guid.Empty
                ? null
                : row.Offer.VendorProductId;
            // Offer sell price is authoritative for this quantity. Catalog DiscountPercent is not
            // confirmed by ResolveProductOffers — keep it only as DiscountPotential until Engagement.
            return product with
            {
                Price = row.Offer.SellPrice,
                VendorPrice = row.Offer.SellPrice,
                VendorProductId = vendorProductId,
                Currency = row.Offer.Currency,
                DiscountPercent = null,
                DiscountPotential = product.DiscountPercent is > 0 || product.DiscountPotential,
                DiscountConfirmed = false,
                SkipReason = row.SkipReason ?? product.SkipReason
            };
        })];
    }

    internal static IReadOnlyList<AssistantProductHit> WithSkipReason(
        IReadOnlyList<AssistantProductHit> products,
        string skipReason) =>
        [.. products.Select(product => product with { SkipReason = skipReason })];

    private const int OfferBatchSize = 100;

    private static async Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveAsync(
        IPricingOfferApi pricing,
        string accessToken,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<PricingProductOfferLine> lines,
        CancellationToken cancellationToken)
    {
        AssistantRequestCache? cache = AssistantRequestCache.Current;
        var resolved = new List<PricingResolvedProductOffer>(lines.Count);
        var missing = new List<PricingProductOfferLine>();
        foreach (PricingProductOfferLine line in lines)
        {
            if (cache is not null
                && cache.TryGetOffer(customerId, storeId, line.ProductId, line.Quantity, out PricingResolvedProductOffer? cached)
                && cached is not null)
            {
                resolved.Add(cached);
                continue;
            }

            missing.Add(line);
        }

        foreach (PricingProductOfferLine[] batch in missing.Chunk(OfferBatchSize))
        {
            cache?.IncrementPricingCalls();
            var pricingWatch = System.Diagnostics.Stopwatch.StartNew();
            Result<IReadOnlyList<PricingResolvedProductOffer>> posted = await pricing.ResolveProductOffersAsync(
                customerId,
                storeId,
                batch,
                accessToken,
                AssistantRequestCache.Current?.PricingUserId is Guid pricingUser && pricingUser != Guid.Empty
                    ? pricingUser
                    : userId,
                isVisitorSession: AssistantRequestCache.Current?.IsVisitorSession ?? false,
                cancellationToken);
            pricingWatch.Stop();
            AssistantRequestCache.Current?.NoteStage("assistant.pricing.resolve", pricingWatch.ElapsedMilliseconds);
            if (posted.IsFailure)
            {
                return posted;
            }

            foreach (PricingResolvedProductOffer offer in posted.Value)
            {
                cache?.RememberOffer(customerId, storeId, offer);
                resolved.Add(offer);
            }
        }

        return resolved;
    }

    private static string SkipReason(Error error) =>
        string.IsNullOrWhiteSpace(error.Code) ? "pricing_unavailable" : error.Code;
}
