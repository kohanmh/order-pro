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
            else
            {
                return new ApplyResult(
                    [.. pricedHits.Select(MarkDiscountCalculationFailed)],
                    0,
                    0,
                    audienceCalls);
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
        var factsFailed = new HashSet<Guid>();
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
                factsFailed.UnionWith(batch);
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
            if (!string.IsNullOrWhiteSpace(hit.SkipReason) || hit.Price is null || factsFailed.Contains(hit.ProductId))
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
                PreviewUnitNet(hit.Price.Value, taxPercent),
                quantity,
                piecesPerCarton,
                categoryIds,
                VendorId: vendorId));
        }

        int engagementCalls = 0;
        var previews = new Dictionary<Guid, EngagementPricePreviewResult>();
        var previewFailed = new HashSet<Guid>(factsFailed);
        foreach (EngagementPricePreviewItem[] batch in previewInputs.Chunk(100))
        {
            engagementCalls++;
            var discountWatch = System.Diagnostics.Stopwatch.StartNew();
            EngagementPricePreviewBatch batchResult =
                await engagement.TryPreviewProductPricesAsync(
                    batch,
                    customerId == Guid.Empty ? null : customerId,
                    customerCategories,
                    storeCategories,
                    vendorId: null,
                    cancellationToken);
            discountWatch.Stop();
            AssistantRequestCache.Current?.NoteStage("assistant.discount.preview", discountWatch.ElapsedMilliseconds);
            if (!batchResult.Succeeded)
            {
                previewFailed.UnionWith(batch.Select(item => item.ProductId));
                continue;
            }

            // Per-line VendorId is the commercial owner. A single top-level vendor
            // must not be copied onto mixed-vendor carts.
            foreach (EngagementPricePreviewResult item in batchResult.Items)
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

                if (previewFailed.Contains(hit.ProductId))
                {
                    return MarkDiscountCalculationFailed(hit) with
                    {
                        TaxPercent = taxPercent,
                        PricedQuantity = quantity
                    };
                }

                if (!previews.TryGetValue(hit.ProductId, out EngagementPricePreviewResult? preview)
                    || !preview.HasDiscount)
                {
                    return ApplyPayable(
                        hit,
                        taxPercent,
                        quantity,
                        lineDiscountMinorUnits: 0,
                        confirmedPercent: null,
                        potential,
                        discountConfirmed: false);
                }

                // MaxMarginPercent must never be presented as DiscountPercent.
                decimal confirmedPercent = preview.DiscountPercent > 0
                    ? preview.DiscountPercent
                    : 0m;
                if (confirmedPercent <= 0 && hit.Price.Value > 0 && preview.FinalUnitPrice >= 0)
                {
                    decimal netList = PreviewUnitNet(hit.Price.Value, taxPercent);
                    if (netList > 0 && preview.FinalUnitPrice < netList)
                    {
                        confirmedPercent = decimal.Round(
                            (netList - preview.FinalUnitPrice) * 100m / netList,
                            2,
                            MidpointRounding.AwayFromZero);
                    }
                }

                long lineDiscount = ResolveLineDiscount(hit.Price.Value, taxPercent, quantity, preview, confirmedPercent);
                bool confirmed = confirmedPercent > 0 || lineDiscount > 0;
                return ApplyPayable(
                    hit,
                    taxPercent,
                    quantity,
                    lineDiscount,
                    confirmed ? confirmedPercent : null,
                    potential: false,
                    discountConfirmed: confirmed);
            })
        ];

        return new ApplyResult(merged, engagementCalls, catalogFactCalls, audienceCalls);
    }

    private static AssistantProductHit MarkDiscountCalculationFailed(AssistantProductHit hit) =>
        hit with
        {
            DiscountConfirmed = false,
            DiscountCalculationFailed = true,
            DiscountAmount = null,
            DiscountPercent = null
        };

    private static decimal PreviewUnitNet(decimal listedPrice, decimal taxPercent)
    {
        if (CommercialMoney.TryWholeMinorUnits(listedPrice, out long listedMinor))
        {
            return CommercialMoney.SettlementNet(listedMinor, taxPercent);
        }

        return AssistantDisplayPricing.NetFromGross(listedPrice, taxPercent);
    }

    private static long ResolveLineDiscount(
        decimal listedPrice,
        decimal taxPercent,
        int quantity,
        EngagementPricePreviewResult preview,
        decimal confirmedPercent)
    {
        if (!CommercialMoney.TryWholeMinorUnits(listedPrice, out long listedMinor))
        {
            return 0;
        }

        long unitNet = CommercialMoney.SettlementNet(listedMinor, taxPercent);
        long lineBase = checked(unitNet * quantity);
        if (preview.LineDiscountAmountMinorUnits > 0)
        {
            return Math.Min(preview.LineDiscountAmountMinorUnits, lineBase);
        }

        if (preview.FinalUnitPrice >= 0
            && CommercialMoney.TryWholeMinorUnits(
                decimal.Round(preview.FinalUnitPrice, 0, MidpointRounding.AwayFromZero),
                out long finalUnit)
            && finalUnit < unitNet)
        {
            long exclusive = checked(finalUnit * quantity);
            return Math.Max(0, lineBase - exclusive);
        }

        if (confirmedPercent > 0
            && CommercialMoney.TryPercentDiscount(lineBase, confirmedPercent, out long percentDiscount))
        {
            return percentDiscount;
        }

        return 0;
    }

    private static AssistantProductHit ApplyPayable(
        AssistantProductHit hit,
        decimal taxPercent,
        int quantity,
        long lineDiscountMinorUnits,
        decimal? confirmedPercent,
        bool potential,
        bool discountConfirmed)
    {
        decimal listed = hit.Price ?? 0m;
        if (!CommercialMoney.TryWholeMinorUnits(listed, out long listedMinor)
            || !CommercialMoney.TrySettlementLine(
                listedMinor,
                quantity,
                taxPercent,
                lineDiscountMinorUnits,
                CommercialMoney.SettlementCurrency,
                out CommercialSettlementLine settlement))
        {
            AssistantDisplayPricing.LineAmounts fallback = AssistantDisplayPricing.Compute(
                listed,
                taxPercent,
                confirmedPercent ?? 0m,
                quantity);
            return hit with
            {
                Price = discountConfirmed ? fallback.FinalUnitPrice : hit.Price,
                VendorPrice = discountConfirmed ? hit.VendorPrice ?? hit.Price : hit.VendorPrice,
                TaxPercent = taxPercent,
                BasePrice = fallback.BaseUnitPrice,
                FinalUnitPrice = fallback.FinalUnitPrice,
                AmountBeforeDiscount = fallback.AmountBeforeDiscount,
                DiscountAmount = discountConfirmed ? fallback.DiscountAmount : 0m,
                TaxAmount = fallback.TaxAmount,
                FinalAmount = fallback.FinalAmount,
                PricedQuantity = quantity,
                DiscountPercent = confirmedPercent,
                DiscountConfirmed = discountConfirmed,
                DiscountPotential = potential
            };
        }

        decimal payableUnit = quantity == 1
            ? settlement.PayableMinorUnits
            : decimal.Round(settlement.PayableMinorUnits / (decimal)quantity, 2, MidpointRounding.AwayFromZero);
        decimal before = checked(listedMinor * quantity);
        decimal reportedUnit = discountConfirmed ? payableUnit : listed;
        return hit with
        {
            Price = discountConfirmed ? payableUnit : hit.Price,
            VendorPrice = discountConfirmed ? hit.VendorPrice ?? listed : hit.VendorPrice,
            TaxPercent = taxPercent,
            BasePrice = settlement.UnitNetMinorUnits,
            FinalUnitPrice = reportedUnit,
            AmountBeforeDiscount = before,
            DiscountAmount = discountConfirmed
                ? CommercialMoney.SavingsAmount((long)before, settlement.PayableMinorUnits)
                : 0m,
            TaxAmount = settlement.TaxMinorUnits,
            FinalAmount = settlement.PayableMinorUnits,
            PricedQuantity = quantity,
            DiscountPercent = confirmedPercent,
            DiscountConfirmed = discountConfirmed,
            DiscountPotential = potential
        };
    }
}
