using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartDisplayPriceApplier
{
    public static async Task<IReadOnlyList<CartResponse>> ApplyAsync(
        IReadOnlyList<CartResponse> carts,
        ICatalogPromotionApi catalog,
        ICustomerStoreAccessApi customers,
        IEngagementPricingApi engagement,
        Guid actorUserId,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (carts.Count == 0 || string.IsNullOrWhiteSpace(bearer))
        {
            return carts;
        }

        var priced = new List<CartResponse>(carts.Count);
        foreach (CartResponse cart in carts)
        {
            priced.Add(await ApplyCartAsync(
                cart,
                catalog,
                customers,
                engagement,
                actorUserId,
                bearer,
                cancellationToken));
        }

        return priced;
    }

    public static async Task<CartResponse> ApplyCartAsync(
        CartResponse cart,
        ICatalogPromotionApi catalog,
        ICustomerStoreAccessApi customers,
        IEngagementPricingApi engagement,
        Guid actorUserId,
        string bearer,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts>? knownFacts = null,
        Action<string, long, string>? stage = null)
    {
        if (cart.VendorBranches.Count == 0)
        {
            return WithTotals(cart, [], new Dictionary<Guid, CartDisplayPrices>()) with { PricingComplete = true };
        }

        if (string.IsNullOrWhiteSpace(bearer))
        {
            return WithTotals(cart, cart.VendorBranches, new Dictionary<Guid, CartDisplayPrices>());
        }

        Guid[] productIds = [.. cart.VendorBranches
            .SelectMany(branch => branch.Items)
            .Select(item => item.Product.Id)
            .Where(id => id != Guid.Empty)
            .Distinct()];

        bool pricingComplete = true;
        var stageWatch = System.Diagnostics.Stopwatch.StartNew();
        int factBatches = 0;
        int factFallbacks = 0;
        Dictionary<Guid, CatalogDiscountFacts> facts = knownFacts is null
            ? []
            : knownFacts.Where(pair => productIds.Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value);

        bool factsBatchFailed = false;
        if (cart.StoreId is Guid storeId && storeId != Guid.Empty)
        {
            foreach (Guid[] group in productIds.Where(id => !facts.ContainsKey(id)).Chunk(100))
            {
                factBatches++;
                Result<IReadOnlyList<CatalogProductDiscountFacts>> batch =
                    await catalog.GetProductDiscountFactsManyAsync(
                        group,
                        cart.CustomerId,
                        storeId,
                        actorUserId,
                        cancellationToken);
                if (batch.IsFailure)
                {
                    factsBatchFailed = true;
                    break;
                }

                foreach (CatalogProductDiscountFacts fact in batch.Value)
                {
                    if (group.Contains(fact.ProductId))
                    {
                        facts[fact.ProductId] = Map(fact);
                    }
                }
            }

            // A failed batch is not retried item by item. Only a successful
            // batch that omitted a requested row may use the single-product read.
            string catalogStatus = "success";
            if (factsBatchFailed)
            {
                catalogStatus = "failed";
            }
            else if (factBatches == 0)
            {
                catalogStatus = "reused";
            }

            stage?.Invoke("catalog-rules", stageWatch.ElapsedMilliseconds, catalogStatus);
            stageWatch.Restart();
            if (!factsBatchFailed)
            {
                foreach (Guid productId in productIds.Where(id => !facts.ContainsKey(id)))
                {
                    factFallbacks++;
                    Result<CatalogProductDiscountFacts> fact = await catalog.GetProductDiscountFactsAsync(
                        productId,
                        cart.CustomerId,
                        storeId,
                        actorUserId,
                        cancellationToken);
                    if (fact.IsSuccess)
                    {
                        facts[productId] = Map(fact.Value);
                    }
                }
            }
        }
        else
        {
            stage?.Invoke("catalog-rules", stageWatch.ElapsedMilliseconds, "store-missing");
            stageWatch.Restart();
        }

        stage?.Invoke("catalog-fact-fallback", stageWatch.ElapsedMilliseconds, $"count={factFallbacks}");
        if (factsBatchFailed || productIds.Any(id => !facts.ContainsKey(id)))
        {
            return Incomplete(cart);
        }

        stageWatch.Restart();
        IReadOnlyList<Guid> customerCategories = [];
        IReadOnlyList<Guid> storeCategories = [];
        bool audienceReady = cart.CustomerId == Guid.Empty;
        if (cart.CustomerId != Guid.Empty)
        {
            CustomerDiscountAudienceLookup audience = await customers.GetDiscountAudienceAsync(
                actorUserId,
                cart.CustomerId,
                cart.StoreId,
                delegated: false,
                cancellationToken);
            if (audience.Succeeded && audience.Audience is not null)
            {
                customerCategories = audience.Audience.CustomerCategoryIds;
                storeCategories = audience.Audience.StoreCategoryIds;
                audienceReady = true;
            }
            else
            {
                pricingComplete = false;
            }
        }

        if (!audienceReady)
        {
            return cart with { PricingComplete = false };
        }

        stage?.Invoke("discount-audience", stageWatch.ElapsedMilliseconds, cart.CustomerId == Guid.Empty ? "skipped" : "done");
        stageWatch.Restart();

        var previewLines = new List<CartPricePreviewLine>();
        var quoteLines = new List<DiscountQuoteLine>();
        var previewItemIds = new List<Guid>();
        foreach (CartVendorBranchResponse branch in cart.VendorBranches)
        {
            foreach (CartItemResponse item in branch.Items)
            {
                if (!facts.TryGetValue(item.Product.Id, out CatalogDiscountFacts? fact))
                {
                    continue;
                }

                int quantity = item.Quantity > 0 ? item.Quantity : 1;
                // Real packaging only: 0 means unknown, and carton-unit schemes must
                // not treat a fabricated 1 as the product's pieces-per-carton.
                int pieces = Math.Max(0, fact.PiecesPerCarton);
                long unitForPreview = TaxInclusivePricing.NetMinorUnits(
                    item.UnitPriceMinorUnits,
                    fact.TaxPercent);
                previewLines.Add(new CartPricePreviewLine(
                    item.Product.Id,
                    unitForPreview,
                    quantity,
                    pieces,
                    fact.CategoryIds,
                    branch.VendorId == Guid.Empty ? null : branch.VendorId,
                    item.Id));
                quoteLines.Add(new DiscountQuoteLine(
                    item.Id,
                    item.Product.Id,
                    branch.VendorId == Guid.Empty ? null : branch.VendorId,
                    quantity,
                    unitForPreview,
                    pieces,
                    fact.CategoryIds,
                    branch.VendorBranchId == Guid.Empty ? null : branch.VendorBranchId));
                previewItemIds.Add(item.Id);
            }
        }

        var discounts = new InProcessEngagementDiscountClient(engagement);
        Dictionary<Guid, CartPricePreviewResult> previewsByItem = [];
        Dictionary<Guid, long> quotedDiscountsByItem = [];
        Dictionary<Guid, CartLineDiscountAllocation[]> quotedDiscountDetailsByItem = [];
        bool hasCartQuote = false;
        bool pricedTogether = false;
        string combinedStatus = previewLines.Count == 0 ? "skipped" : "fallback";
        if (previewLines.Count > 0 && audienceReady)
        {
            Result<CartPricingBundle> bundle = await discounts.PriceCartAsync(
                cart.CustomerId == Guid.Empty ? null : cart.CustomerId,
                customerCategories,
                storeCategories,
                cart.CouponCodes,
                previewLines,
                quoteLines,
                bearer,
                cancellationToken,
                storeId: cart.StoreId);
            if (bundle.IsSuccess)
            {
                pricedTogether = true;
                combinedStatus = "shared";
                ApplyPreview(bundle.Value.Previews, previewItemIds, previewsByItem, ref pricingComplete);
                if (bundle.Value.Quote is not null)
                {
                    hasCartQuote = true;
                    ApplyQuote(bundle.Value.Quote, quotedDiscountsByItem, quotedDiscountDetailsByItem);
                }
                else if (quoteLines.Count > 0 && cart.CustomerId != Guid.Empty)
                {
                    combinedStatus = "quote-missing";
                }
            }
            else if (!CanRecover(bundle.Error))
            {
                stage?.Invoke("preview-quote", stageWatch.ElapsedMilliseconds, "not-recoverable");
                return Incomplete(cart);
            }
            else
            {
                combinedStatus = bundle.Error.Code switch
                {
                    "Ordering.DiscountQuoteTimedOut" => "fallback-timeout",
                    "Ordering.DiscountQuoteHttpFailed" => "fallback-http",
                    "Ordering.DiscountQuoteIncomplete" => "fallback-incomplete",
                    _ => "fallback"
                };
            }
        }
        stage?.Invoke("preview-quote", stageWatch.ElapsedMilliseconds, combinedStatus);
        stageWatch.Restart();

        bool quoteRequired = quoteLines.Count > 0 && cart.CustomerId != Guid.Empty;
        bool recoverPreview = !pricedTogether && previewLines.Count > 0 && audienceReady;
        bool recoverQuote = quoteRequired && !hasCartQuote && audienceReady;
        using var recoveryBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (recoverPreview || recoverQuote)
        {
            recoveryBudget.CancelAfter(TimeSpan.FromSeconds(5));
        }

        string previewStatus = recoverPreview ? "separate" : "skipped";
        if (recoverPreview)
        {
            try
            {
                Result<IReadOnlyList<CartPricePreviewResult>> preview = await discounts.PreviewPricesAsync(
                    cart.CustomerId == Guid.Empty ? null : cart.CustomerId,
                    customerCategories,
                    storeCategories,
                    previewLines,
                    bearer,
                    recoveryBudget.Token,
                    storeId: cart.StoreId);
                if (preview.IsSuccess)
                {
                    ApplyPreview(preview.Value, previewItemIds, previewsByItem, ref pricingComplete);
                }
                else
                {
                    previewStatus = "failed";
                    pricingComplete = false;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                previewStatus = "timeout";
                pricingComplete = false;
            }
        }
        stage?.Invoke("preview", stageWatch.ElapsedMilliseconds, previewStatus);
        stageWatch.Restart();

        if (recoverQuote)
        {
            try
            {
                Result<CheckoutDiscountQuote> quote = await discounts.QuoteAsync(
                    cart.CustomerId,
                    customerCategories,
                    storeCategories,
                    cart.CouponCodes,
                    quoteLines,
                    bearer,
                    recoveryBudget.Token);
                if (quote.IsSuccess)
                {
                    hasCartQuote = true;
                    ApplyQuote(quote.Value, quotedDiscountsByItem, quotedDiscountDetailsByItem);
                }
                else
                {
                    pricingComplete = false;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                pricingComplete = false;
            }
        }
        string quoteStatus = "separate";
        if (!recoverQuote)
        {
            quoteStatus = "skipped";
        }
        else if (!hasCartQuote)
        {
            quoteStatus = "failed";
        }
        stage?.Invoke("quote", stageWatch.ElapsedMilliseconds, quoteStatus);
        if (quoteRequired && !hasCartQuote)
        {
            return Incomplete(cart);
        }

        var linePrices = new Dictionary<Guid, CartDisplayPrices>();
        CartVendorBranchResponse[] branches = [.. cart.VendorBranches.Select(branch =>
        {
            CartItemResponse[] items = [.. branch.Items.Select(item =>
            {
                decimal taxPercent = facts.TryGetValue(item.Product.Id, out CatalogDiscountFacts? fact)
                    ? fact.TaxPercent
                    : 0m;
                int quantity = item.Quantity > 0 ? item.Quantity : 1;
                CartPricePreviewResult? preview = previewsByItem.GetValueOrDefault(item.Id);
                decimal lineDiscount = hasCartQuote
                    ? quotedDiscountsByItem.GetValueOrDefault(item.Id)
                    : ResolveLineDiscount(
                        item.UnitPriceMinorUnits,
                        quantity,
                        taxPercent,
                        preview);
                CartDisplayPrices line = CartDisplayPricing.ComputeLine(
                    item.UnitPriceMinorUnits,
                    quantity,
                    taxPercent,
                    lineDiscount);
                linePrices[item.Id] = line;
                CartDisplayPrices lineBeforeDiscount = CartDisplayPricing.ComputeLine(
                    item.UnitPriceMinorUnits,
                    quantity,
                    taxPercent,
                    0m);
                CartLineAppliedDiscountResponse[] appliedDiscounts =
                    quotedDiscountDetailsByItem
                        .GetValueOrDefault(item.Id, [])
                        .Select(discount => new CartLineAppliedDiscountResponse(
                            discount.DiscountId,
                            discount.Name,
                            discount.Code,
                            lineBeforeDiscount.BasePrice <= 0
                                ? 0m
                                : decimal.Round(
                                    Math.Clamp(
                                        discount.AmountMinorUnits * 100m
                                            / lineBeforeDiscount.BasePrice,
                                        0m,
                                        100m),
                                    2,
                                    MidpointRounding.AwayFromZero),
                            discount.AmountMinorUnits))
                        .OrderByDescending(discount => discount.AmountMinorUnits)
                        .ThenBy(discount => discount.Name, StringComparer.Ordinal)
                        .ToArray();
                decimal maxMargin = 0m;
                if (preview is not null && preview.MaxMarginPercent > 0)
                {
                    maxMargin = preview.MaxMarginPercent;
                }
                else if (preview is not null)
                {
                    maxMargin = preview.DiscountPercent;
                }
                return item with
                {
                    Price = CartPriceRefs.FromLineDiscount(
                        item.Price.Id,
                        item.UnitPriceMinorUnits,
                        quantity,
                        taxPercent,
                        lineDiscount,
                        maxMargin),
                    AppliedDiscounts = appliedDiscounts
                };
            })];
            return branch with { Items = items };
        })];

        return WithTotals(cart, branches, linePrices) with { PricingComplete = pricingComplete };
    }

    private static CartResponse Incomplete(CartResponse cart) =>
        cart with { PricingComplete = false };

    private static bool CanRecover(Error error) =>
        error.Code is "Ordering.DiscountQuoteTimedOut"
            or "Ordering.DiscountQuoteHttpFailed"
            or "Ordering.DiscountQuoteIncomplete"
            or "Ordering.DiscountQuoteFailed";

    private static CatalogDiscountFacts Map(CatalogProductDiscountFacts facts) =>
        new(
            facts.ProductId,
            facts.ProductName,
            facts.ProductSku,
            facts.Unit,
            facts.MinOrderQuantity,
            facts.MaxOrderQuantity,
            facts.PackSize,
            facts.PiecesPerCarton,
            facts.TaxPercent,
            facts.CategoryIds,
            facts.AllowedPaymentMethodIds,
            facts.AllowedDeliveryMethodIds);

    private static decimal ResolveLineDiscount(
        long listedUnitMinorUnits,
        int quantity,
        decimal taxPercent,
        CartPricePreviewResult? preview)
    {
        if (preview is null)
        {
            return 0m;
        }

        if (preview.LineDiscountAmountMinorUnits > 0)
        {
            return preview.LineDiscountAmountMinorUnits;
        }

        if (preview.DiscountPercent <= 0)
        {
            return 0m;
        }

        // Fallback when older Engagement builds omit line discount: percent of exclusive line base.
        CartDisplayPrices line = CartDisplayPricing.ComputeLine(listedUnitMinorUnits, quantity, taxPercent, 0m);
        return decimal.Round(
            line.BasePrice * Math.Min(100m, preview.DiscountPercent) / 100m,
            0,
            MidpointRounding.AwayFromZero);
    }

    private static CartResponse WithTotals(
        CartResponse cart,
        IReadOnlyList<CartVendorBranchResponse> branches,
        IReadOnlyDictionary<Guid, CartDisplayPrices> linePrices)
    {
        CartVendorBranchResponse[] priced = [.. branches.Select(branch =>
        {
            CartDisplayPrices totals = linePrices.Count == 0
                ? CartDisplayTotals.Sum(branch.Items)
                : CartDisplayTotals.SumLines(
                    branch.Items.Select(item =>
                        linePrices.TryGetValue(item.Id, out CartDisplayPrices? line)
                            ? line
                            : CartDisplayPricing.ComputeLine(item.UnitPriceMinorUnits, item.Quantity, 0m, 0m)));
            SettlementMinorUnits settlement = ToSettlement(totals);
            return branch with
            {
                SubtotalMinorUnits = settlement.SubtotalMinorUnits,
                DiscountMinorUnits = settlement.DiscountMinorUnits,
                TaxMinorUnits = settlement.TaxMinorUnits,
                PayableMinorUnits = settlement.PayableMinorUnits,
                Price = totals.Price,
                BasePrice = totals.BasePrice,
                DiscountPrice = totals.DiscountPrice,
                FinalPrice = totals.FinalPrice
            };
        })];
        CartDisplayPrices cartTotals = linePrices.Count == 0
            ? CartDisplayTotals.Sum(priced.SelectMany(branch => branch.Items))
            : CartDisplayTotals.SumLines(linePrices.Values);
        SettlementMinorUnits cartSettlement = ToSettlement(cartTotals);
        return cart with
        {
            VendorBranches = priced,
            SubtotalMinorUnits = cartSettlement.SubtotalMinorUnits,
            DiscountMinorUnits = cartSettlement.DiscountMinorUnits,
            TaxMinorUnits = cartSettlement.TaxMinorUnits,
            TotalMinorUnits = cartSettlement.PayableMinorUnits,
            SavingsMinorUnits = cartSettlement.DiscountMinorUnits,
            Price = cartTotals.Price,
            BasePrice = cartTotals.BasePrice,
            DiscountPrice = cartTotals.DiscountPrice,
            FinalPrice = cartTotals.FinalPrice
        };
    }

    private static void ApplyPreview(
        IReadOnlyList<CartPricePreviewResult> results,
        List<Guid> previewItemIds,
        Dictionary<Guid, CartPricePreviewResult> previewsByItem,
        ref bool pricingComplete)
    {
        var expected = previewItemIds.ToHashSet();
        var seen = new HashSet<Guid>();
        foreach (CartPricePreviewResult result in results)
        {
            if (result.ItemId == Guid.Empty || !expected.Contains(result.ItemId) || !seen.Add(result.ItemId))
            {
                pricingComplete = false;
                continue;
            }

            previewsByItem[result.ItemId] = result;
        }

        if (seen.Count != expected.Count)
        {
            pricingComplete = false;
        }
    }

    private static void ApplyQuote(
        CheckoutDiscountQuote quote,
        Dictionary<Guid, long> quotedDiscountsByItem,
        Dictionary<Guid, CartLineDiscountAllocation[]> quotedDiscountDetailsByItem)
    {
        foreach (IGrouping<Guid, DiscountAllocation> group in quote.Applied
            .SelectMany(discount => discount.Allocations)
            .GroupBy(allocation => allocation.ItemId))
        {
            quotedDiscountsByItem[group.Key] = group.Sum(allocation => allocation.AmountMinorUnits);
        }

        foreach (IGrouping<Guid, CartLineDiscountAllocation> group in quote.Applied
            .SelectMany(discount => discount.Allocations
                .Where(allocation => allocation.AmountMinorUnits > 0)
                .Select(allocation => new CartLineDiscountAllocation(
                    allocation.ItemId,
                    discount.DiscountId,
                    discount.Name,
                    discount.Code,
                    allocation.AmountMinorUnits)))
            .GroupBy(allocation => allocation.ItemId))
        {
            quotedDiscountDetailsByItem[group.Key] = group.ToArray();
        }
    }

    private static SettlementMinorUnits ToSettlement(CartDisplayPrices totals)
    {
        long subtotal = (long)decimal.Round(totals.BasePrice, 0, MidpointRounding.AwayFromZero);
        long afterDiscount = (long)decimal.Round(totals.DiscountPrice, 0, MidpointRounding.AwayFromZero);
        long payable = (long)decimal.Round(totals.FinalPrice, 0, MidpointRounding.AwayFromZero);
        long discount = checked(subtotal - afterDiscount);
        long tax = checked(payable - afterDiscount);
        return new SettlementMinorUnits(subtotal, discount, tax, payable);
    }

    private readonly record struct SettlementMinorUnits(
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long PayableMinorUnits);

    private sealed record CartLineDiscountAllocation(
        Guid ItemId,
        Guid DiscountId,
        string Name,
        string Code,
        long AmountMinorUnits);
}
