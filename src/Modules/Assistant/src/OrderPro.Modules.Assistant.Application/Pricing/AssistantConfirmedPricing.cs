using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Commerce;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Pricing;

/// <summary>
/// Applies Engagement product-price preview on top of Pricing sell prices.
/// Confirmed discounts only — catalog percent and margin are never treated as applied savings.
/// Does not mutate carts or reserve discounts.
/// </summary>
internal static class AssistantConfirmedPricing
{
    internal sealed record ApplyResult(
        IReadOnlyList<AssistantProductHit> Hits,
        int EngagementCalls,
        int CatalogFactCalls,
        int AudienceCalls);

    internal static async Task<ApplyResult> ApplyAsync(
        IEngagementPricingApi engagement,
        ICustomerStoreAccessApi customers,
        ICatalogQueryApi catalog,
        Guid customerId,
        Guid storeId,
        Guid userId,
        IReadOnlyList<AssistantProductHit> pricedHits,
        IReadOnlyDictionary<Guid, int>? quantities,
        CancellationToken cancellationToken)
    {
        if (pricedHits.Count == 0)
        {
            return new ApplyResult(pricedHits, 0, 0, 0);
        }

        int audienceCalls = 0;
        IReadOnlyList<Guid> customerCategories = [];
        IReadOnlyList<Guid> storeCategories = [];
        CustomerCommerceScope? commerce = AssistantRequestCache.Current?.Commerce;
        if (commerce is { Accessible: true }
            && commerce.CustomerId == customerId
            && commerce.StoreId == storeId)
        {
            customerCategories = commerce.CustomerCategoryIds;
            storeCategories = commerce.StoreCategoryIds;
        }
        else if (customerId != Guid.Empty && storeId != Guid.Empty && userId != Guid.Empty)
        {
            audienceCalls = 1;
            CustomerStorefrontAudienceLookup lookup = await customers.GetStorefrontAudienceAsync(
                userId,
                customerId,
                storeId,
                cancellationToken);
            if (lookup.Status == CustomerStorefrontAudienceStatus.Accessible
                && lookup.Audience is not null)
            {
                customerCategories = lookup.Audience.CustomerCategoryIds ?? [];
                storeCategories = lookup.Audience.StoreCategoryIds ?? [];
            }
        }

        Guid[] productIds =
        [
            .. pricedHits
                .Where(hit => string.IsNullOrWhiteSpace(hit.SkipReason) && hit.Price is not null)
                .Select(hit => hit.ProductId)
                .Distinct()
        ];

        int catalogFactCalls = 0;
        var facts = new Dictionary<Guid, CatalogProductDiscountFacts>();
        foreach (Guid[] batch in productIds.Chunk(100))
        {
            catalogFactCalls++;
            var factsWatch = System.Diagnostics.Stopwatch.StartNew();
            Result<IReadOnlyList<CatalogProductDiscountFacts>> loaded =
                await catalog.GetProductDiscountFactsManyAsync(
                    batch,
                    customerId,
                    storeId,
                    userId,
                    cancellationToken);
            factsWatch.Stop();
            AssistantRequestCache.Current?.NoteStage("assistant.catalog.facts", factsWatch.ElapsedMilliseconds);
            if (loaded.IsFailure)
            {
                continue;
            }

            foreach (CatalogProductDiscountFacts fact in loaded.Value)
            {
                facts[fact.ProductId] = fact;
            }
        }

        var previewInputs = new List<EngagementPricePreviewItem>();
        foreach (AssistantProductHit hit in pricedHits)
        {
            if (!string.IsNullOrWhiteSpace(hit.SkipReason) || hit.Price is null)
            {
                continue;
            }

            int quantity = 1;
            if (quantities is not null
                && quantities.TryGetValue(hit.ProductId, out int requested)
                && requested > 0)
            {
                quantity = requested;
            }

            decimal taxPercent = hit.TaxPercent
                ?? (facts.TryGetValue(hit.ProductId, out CatalogProductDiscountFacts? taxFact)
                    ? taxFact.TaxPercent
                    : 0m);
            IReadOnlyList<Guid> categoryIds = facts.TryGetValue(hit.ProductId, out CatalogProductDiscountFacts? fact)
                ? fact.CategoryIds ?? []
                : [];
            int piecesPerCarton = facts.TryGetValue(hit.ProductId, out CatalogProductDiscountFacts? packFact)
                ? Math.Max(0, packFact.PiecesPerCarton)
                : 0;
            Guid? vendorId = facts.TryGetValue(hit.ProductId, out CatalogProductDiscountFacts? vendorFact)
                && vendorFact.VendorId != Guid.Empty
                ? vendorFact.VendorId
                : null;

            previewInputs.Add(new EngagementPricePreviewItem(
                hit.ProductId,
                AssistantDisplayPricing.NetFromGross(hit.Price.Value, taxPercent),
                quantity,
                piecesPerCarton,
                categoryIds,
                VendorId: vendorId));
        }

        int engagementCalls = 0;
        var previews = new Dictionary<Guid, EngagementPricePreviewResult>();
        foreach (EngagementPricePreviewItem[] batch in previewInputs.Chunk(100))
        {
            engagementCalls++;
            var discountWatch = System.Diagnostics.Stopwatch.StartNew();
            IReadOnlyList<EngagementPricePreviewResult> batchResult =
                await engagement.PreviewProductPricesAsync(
                    batch,
                    customerId == Guid.Empty ? null : customerId,
                    customerCategories,
                    storeCategories,
                    vendorId: null,
                    cancellationToken);
            discountWatch.Stop();
            AssistantRequestCache.Current?.NoteStage("assistant.discount.preview", discountWatch.ElapsedMilliseconds);
            // Per-line VendorId is the commercial owner. A single top-level vendor
            // must not be copied onto mixed-vendor carts.
            foreach (EngagementPricePreviewResult item in batchResult)
            {
                previews[item.ProductId] = item;
            }
        }

        AssistantProductHit[] merged =
        [
            .. pricedHits.Select(hit =>
            {
                int quantity = 1;
                if (quantities is not null
                    && quantities.TryGetValue(hit.ProductId, out int requested)
                    && requested > 0)
                {
                    quantity = requested;
                }

                decimal taxPercent = hit.TaxPercent
                    ?? (facts.TryGetValue(hit.ProductId, out CatalogProductDiscountFacts? taxFact)
                        ? taxFact.TaxPercent
                        : 0m);

                // Catalog percent is potential only until Engagement confirms HasDiscount.
                bool potential = hit.DiscountPercent is > 0;
                if (hit.Price is null || !string.IsNullOrWhiteSpace(hit.SkipReason))
                {
                    return hit with
                    {
                        TaxPercent = taxPercent,
                        PricedQuantity = quantity,
                        DiscountConfirmed = false,
                        DiscountPotential = potential,
                        DiscountPercent = null
                    };
                }

                if (!previews.TryGetValue(hit.ProductId, out EngagementPricePreviewResult? preview)
                    || !preview.HasDiscount)
                {
                    AssistantDisplayPricing.LineAmounts plain = AssistantDisplayPricing.Compute(
                        hit.Price.Value,
                        taxPercent,
                        discountPercent: 0m,
                        quantity);
                    return hit with
                    {
                        TaxPercent = taxPercent,
                        BasePrice = plain.BaseUnitPrice,
                        FinalUnitPrice = plain.FinalUnitPrice,
                        AmountBeforeDiscount = plain.AmountBeforeDiscount,
                        DiscountAmount = 0m,
                        TaxAmount = plain.TaxAmount,
                        FinalAmount = plain.FinalAmount,
                        PricedQuantity = quantity,
                        DiscountConfirmed = false,
                        DiscountPotential = potential,
                        // Never surface unconfirmed catalog/margin percent as confirmed discount.
                        DiscountPercent = null
                    };
                }

                // MaxMarginPercent must never be presented as DiscountPercent.
                decimal confirmedPercent = preview.DiscountPercent > 0
                    ? preview.DiscountPercent
                    : 0m;
                if (confirmedPercent <= 0 && hit.Price.Value > 0 && preview.FinalUnitPrice >= 0)
                {
                    decimal netList = AssistantDisplayPricing.NetFromGross(hit.Price.Value, taxPercent);
                    if (netList > 0 && preview.FinalUnitPrice < netList)
                    {
                        confirmedPercent = decimal.Round(
                            (netList - preview.FinalUnitPrice) * 100m / netList,
                            2,
                            MidpointRounding.AwayFromZero);
                    }
                }

                AssistantDisplayPricing.LineAmounts amounts = AssistantDisplayPricing.Compute(
                    hit.Price.Value,
                    taxPercent,
                    confirmedPercent,
                    quantity);

                // Prefer Engagement absolute net when it is a real ceiling below percent-derived exclusive.
                decimal engagementNet = decimal.Round(preview.FinalUnitPrice, 2, MidpointRounding.AwayFromZero);
                decimal finalUnit = amounts.FinalUnitPrice;
                decimal discountUnit = amounts.DiscountUnitPrice;
                if (engagementNet >= 0m && engagementNet < amounts.DiscountUnitPrice)
                {
                    discountUnit = engagementNet;
                    finalUnit = discountUnit + AssistantDisplayPricing.CalculateLineTax(discountUnit, taxPercent);
                }

                decimal before = amounts.ListedUnitPrice * quantity;
                decimal finalAmount = finalUnit * quantity;
                decimal discountAmount = Math.Max(0m, before - finalAmount);

                return hit with
                {
                    Price = finalUnit,
                    VendorPrice = hit.VendorPrice ?? hit.Price,
                    TaxPercent = taxPercent,
                    BasePrice = amounts.BaseUnitPrice,
                    FinalUnitPrice = finalUnit,
                    AmountBeforeDiscount = before,
                    DiscountAmount = discountAmount,
                    TaxAmount = AssistantDisplayPricing.CalculateLineTax(discountUnit, taxPercent) * quantity,
                    FinalAmount = finalAmount,
                    PricedQuantity = quantity,
                    DiscountPercent = confirmedPercent,
                    DiscountConfirmed = confirmedPercent > 0 || finalUnit == 0m && before > 0m,
                    DiscountPotential = false
                };
            })
        ];

        return new ApplyResult(merged, engagementCalls, catalogFactCalls, audienceCalls);
    }
}
