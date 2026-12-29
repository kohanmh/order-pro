using MediatR;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;

internal sealed class GetPromotionCartQueryHandler(
    ISender sender,
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog,
    IPricingApi pricing,
    IEngagementApi engagement,
    ICustomerApi customers)
    : IQueryHandler<GetPromotionCartQuery, PromotionCartSnapshot>
{
    public async Task<Result<PromotionCartSnapshot>> Handle(
        GetPromotionCartQuery request,
        CancellationToken cancellationToken)
    {
        Result<CartResponse> cartResult = await sender.Send(
            new GetCartQuery(request.ActorUserId, request.CartId, request.BearerToken),
            cancellationToken);
        if (cartResult.IsFailure)
        {
            return Result.Failure<PromotionCartSnapshot>(cartResult.Error);
        }

        CartResponse cart = cartResult.Value;
        if (cart.CustomerId != request.CustomerId || cart.StoreId != request.StoreId)
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.NotFound(request.CartId));
        }

        if (!request.IgnoreCartRowVersion
            && !string.Equals(cart.RowVersion, request.CartRowVersion, StringComparison.Ordinal))
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
        }
        if (!cart.PricingComplete && !request.AllowIncompletePricing)
        {
            return Result.Failure<PromotionCartSnapshot>(OrderingErrors.DiscountQuoteFailed);
        }

        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items = cart.VendorBranches
            .SelectMany(branch => branch.Items.Select(item => (Branch: branch, Item: item)))
            .ToArray();
        if (items.Length == 0)
        {
            if (!request.IgnoreCartRowVersion
                && !await VersionMatchesAsync(request, cart.RowVersion, cancellationToken))
            {
                return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
            }
            return new PromotionCartSnapshot(
                cart.Id, cart.RowVersion, cart.CouponCodes, [], [], cart.PricingComplete);
        }

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> factsResult =
            await LoadCatalogFactsAsync(request, cart, items, cancellationToken);
        if (factsResult.IsFailure)
        {
            return Result.Failure<PromotionCartSnapshot>(factsResult.Error);
        }

        // Status / GetLatest reuses the display cart price + Engagement allocations
        // already computed by GetCart. Strict GetAsync still re-verifies Pricing and
        // re-quotes so progress and applied amounts stay on one verified basis.
        if (request.AllowPriceMetadataDrift)
        {
            return await BuildFromDisplayCartAsync(
                request, cart, items, factsResult.Value, cancellationToken);
        }

        return await BuildWithVerifiedPricingAsync(
            request, cart, items, factsResult.Value, cancellationToken);
    }

    private async Task<Result<PromotionCartSnapshot>> BuildFromDisplayCartAsync(
        GetPromotionCartQuery request,
        CartResponse cart,
        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts,
        CancellationToken cancellationToken)
    {
        bool pricingComplete = cart.PricingComplete;
        PromotionCartLine[] lines = BuildLinesFromCartPrices(items, facts);

        if (!request.IgnoreCartRowVersion
            && !await VersionMatchesAsync(request, cart.RowVersion, cancellationToken))
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
        }

        PromotionCartAppliedDiscount[] applied = pricingComplete
            ? PromotionCartDiscounts.FromItems([.. items.Select(x => x.Item)])
            : [];

        return new PromotionCartSnapshot(
            cart.Id,
            cart.RowVersion,
            cart.CouponCodes,
            lines,
            pricingComplete ? applied : [],
            pricingComplete);
    }

    private async Task<Result<PromotionCartSnapshot>> BuildWithVerifiedPricingAsync(
        GetPromotionCartQuery request,
        CartResponse cart,
        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts,
        CancellationToken cancellationToken)
    {
        PricingVerifiedOfferRequest[] quoteRequests =
        [
            .. items.Select(x => new PricingVerifiedOfferRequest(x.Item.VendorProductId, x.Item.Quantity)).Distinct()
        ];
        Result<IReadOnlyList<PricingVerifiedOffer>> offerResult = await pricing.ResolveVerifiedOffersAsync(
            cart.CustomerId, request.StoreId, quoteRequests, request.BearerToken,
            request.PricingUserId, request.IsVisitorSession, cancellationToken);
        Result<IReadOnlyList<VerifiedQuote>> quoteResult = offerResult.IsFailure
            ? Result.Failure<IReadOnlyList<VerifiedQuote>>(offerResult.Error)
            : Result.Success<IReadOnlyList<VerifiedQuote>>([.. offerResult.Value.Select(Map)]);
        if (quoteResult.IsFailure)
        {
            if (!request.AllowIncompletePricing)
            {
                return Result.Failure<PromotionCartSnapshot>(quoteResult.Error);
            }

            quoteResult = Result.Success<IReadOnlyList<VerifiedQuote>>([]);
        }
        bool completeQuotes = quoteResult.Value.Count == quoteRequests.Length
            && !quoteResult.Value.Where((quote, index) =>
                quote.VendorProductId != quoteRequests[index].VendorProductId).Any();
        if (!completeQuotes
            && !request.AllowIncompletePricing)
        {
            return Result.Failure<PromotionCartSnapshot>(OrderingErrors.PricingQuoteFailed);
        }

        if (!completeQuotes)
        {
            quoteResult = Result.Success<IReadOnlyList<VerifiedQuote>>([]);
        }

        var quotes = quoteRequests
            .Zip(quoteResult.Value)
            .ToDictionary(
                pair => new VerifiedQuoteRequest(pair.First.VendorProductId, pair.First.Quantity),
                pair => pair.Second);
        bool pricingComplete = cart.PricingComplete && completeQuotes;
        foreach ((CartVendorBranchResponse branch, CartItemResponse item) in items)
        {
            if (!quotes.TryGetValue(
                    new VerifiedQuoteRequest(item.VendorProductId, item.Quantity),
                    out VerifiedQuote quote))
            {
                continue;
            }

            Result<long> unit = CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency);
            if (unit.IsFailure)
            {
                if (!request.AllowIncompletePricing)
                {
                    return Result.Failure<PromotionCartSnapshot>(unit.Error);
                }

                pricingComplete = false;
                continue;
            }

            bool identityChanged = quote.ProductId != item.Product.Id
                || quote.VendorProductId != item.VendorProductId
                || quote.VendorId != branch.VendorId
                || quote.VendorBranchId != branch.VendorBranchId;
            bool priceChanged = quote.PriceId != item.Price.Id
                || unit.Value != item.UnitPriceMinorUnits
                || !string.Equals(quote.Currency, item.Currency, StringComparison.Ordinal)
                || !request.AllowPriceMetadataDrift
                    && (!CatalogFallback(quote, item)
                        || quote.ValidFromUtc != item.PriceValidFromUtc
                        || quote.ValidUntilUtc != item.PriceValidUntilUtc);
            if (identityChanged || priceChanged && !request.AllowPriceMetadataDrift)
            {
                if (!request.AllowPriceMetadataDrift)
                {
                    return Result.Failure<PromotionCartSnapshot>(CartErrors.PriceChanged);
                }

                pricingComplete = false;
            }
        }

        PromotionCartLine[] lines =
        [
            .. items.Select(x =>
            {
                CatalogDiscountFacts fact = facts[x.Item.Product.Id];
                return new PromotionCartLine(
                    x.Item.Id,
                    x.Item.Product.Id,
                    x.Branch.VendorId,
                    x.Branch.VendorBranchId,
                    x.Item.Quantity,
                    TaxInclusivePricing.NetMinorUnits(
                        quotes.TryGetValue(
                            new VerifiedQuoteRequest(x.Item.VendorProductId, x.Item.Quantity),
                            out VerifiedQuote quote)
                            && quote.ProductId == x.Item.Product.Id
                            && quote.VendorProductId == x.Item.VendorProductId
                            && quote.VendorId == x.Branch.VendorId
                            && quote.VendorBranchId == x.Branch.VendorBranchId
                            && CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency).IsSuccess
                            ? CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency).Value
                            : x.Item.UnitPriceMinorUnits,
                        fact.TaxPercent),
                    Math.Max(0, fact.PiecesPerCarton),
                    Math.Max(0, fact.PackSize),
                    fact.CategoryIds);
            })
        ];
        if (!request.IgnoreCartRowVersion
            && !await VersionMatchesAsync(request, cart.RowVersion, cancellationToken))
        {
            return Result.Failure<PromotionCartSnapshot>(CartErrors.ConcurrencyConflict);
        }

        PromotionCartAppliedDiscount[] applied = [];
        if (pricingComplete)
        {
            Result<PromotionCartAppliedDiscount[]> quotedApplied = await QuoteAppliedAsync(
                request,
                cart,
                lines,
                cancellationToken);
            if (quotedApplied.IsFailure)
            {
                if (!request.AllowIncompletePricing)
                {
                    return Result.Failure<PromotionCartSnapshot>(quotedApplied.Error);
                }

                pricingComplete = false;
            }
            else
            {
                applied = quotedApplied.Value;
            }
        }

        return new PromotionCartSnapshot(
            cart.Id,
            cart.RowVersion,
            cart.CouponCodes,
            lines,
            pricingComplete ? applied : [],
            pricingComplete);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> LoadCatalogFactsAsync(
        GetPromotionCartQuery request,
        CartResponse cart,
        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. items.Select(x => x.Item.Product.Id).Distinct()];
        Result<DiscountSuggestionCatalogFactsBatching.LoadOutcome> loaded =
            await DiscountSuggestionCatalogFactsBatching.LoadAsync(
                catalog,
                productIds,
                cart.CustomerId,
                request.StoreId,
                request.ActorUserId,
                static facts => Map(facts),
                onBatch: null,
                cancellationToken);
        return loaded.IsFailure
            ? Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(loaded.Error)
            : Result.Success(loaded.Value.Facts);
    }

    private static PromotionCartLine[] BuildLinesFromCartPrices(
        (CartVendorBranchResponse Branch, CartItemResponse Item)[] items,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts) =>
        [
            .. items.Select(x =>
            {
                CatalogDiscountFacts fact = facts[x.Item.Product.Id];
                return new PromotionCartLine(
                    x.Item.Id,
                    x.Item.Product.Id,
                    x.Branch.VendorId,
                    x.Branch.VendorBranchId,
                    x.Item.Quantity,
                    TaxInclusivePricing.NetMinorUnits(x.Item.UnitPriceMinorUnits, fact.TaxPercent),
                    Math.Max(0, fact.PiecesPerCarton),
                    Math.Max(0, fact.PackSize),
                    fact.CategoryIds);
            })
        ];

    private async Task<Result<PromotionCartAppliedDiscount[]>> QuoteAppliedAsync(
        GetPromotionCartQuery request,
        CartResponse cart,
        IReadOnlyList<PromotionCartLine> lines,
        CancellationToken cancellationToken)
    {
        CustomerDiscountAudienceLookup audience = await customers.GetDiscountAudienceAsync(
            request.ActorUserId,
            request.CustomerId,
            request.StoreId,
            delegated: false,
            cancellationToken);
        if (!audience.Succeeded || audience.Audience is null)
        {
            return Result.Failure<PromotionCartAppliedDiscount[]>(OrderingErrors.DiscountQuoteFailed);
        }

        EngagementCartPricingResult quoted = await engagement.QuoteCartAsync(
            request.CustomerId,
            audience.Audience.CustomerCategoryIds,
            audience.Audience.StoreCategoryIds,
            cart.CouponCodes,
            [
                .. lines.Select(line => new EngagementCartPriceLine(
                    line.ItemId,
                    line.ProductId,
                    line.VendorId,
                    line.Quantity,
                    line.UnitPriceMinorUnits,
                    line.PiecesPerCarton,
                    line.CategoryIds,
                    line.VendorBranchId))
            ],
            paymentMethodId: null,
            cancellationToken);
        if (!quoted.Succeeded || quoted.Quote is null)
        {
            return Result.Failure<PromotionCartAppliedDiscount[]>(OrderingErrors.DiscountQuoteFailed);
        }

        PromotionCartAppliedDiscount[] monetary =
        [
            .. quoted.Quote.Applied
                .Where(discount => discount.AmountMinorUnits > 0)
                .Select(discount => new PromotionCartAppliedDiscount(
                    discount.DiscountId,
                    discount.AmountMinorUnits))
        ];
        HashSet<Guid> monetaryIds = [.. monetary.Select(discount => discount.DiscountId)];
        PromotionCartAppliedDiscount[] gifts =
        [
            .. quoted.Quote.VolumeRewards
                .Select(reward => reward.DiscountId)
                .Where(discountId => discountId != Guid.Empty && monetaryIds.Add(discountId))
                .Distinct()
                .Select(discountId => new PromotionCartAppliedDiscount(discountId, 0))
        ];
        return Result.Success<PromotionCartAppliedDiscount[]>([.. monetary, .. gifts]);
    }

    private static bool CatalogFallback(VerifiedQuote quote, CartItemResponse item) =>
        item.Price.Id == Guid.Empty
        && quote.PriceId == Guid.Empty
        && string.Equals(quote.PricingSource, "base_price", StringComparison.OrdinalIgnoreCase);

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

    private static VerifiedQuote Map(PricingVerifiedOffer quote) =>
        new(
            quote.VendorProductId,
            quote.ProductId,
            quote.VendorId,
            quote.VendorBranchId,
            quote.PriceId,
            quote.SellPrice,
            quote.UnitCost,
            quote.PricingSource,
            quote.PricingReference,
            quote.VendorName,
            quote.Currency,
            quote.PricedAtUtc,
            quote.ValidFromUtc,
            quote.ValidUntilUtc,
            quote.OfferMinimumQuantity,
            quote.SupportedPaymentMethodIds,
            quote.SupportedDeliveryMethodIds);

    private async Task<bool> VersionMatchesAsync(
        GetPromotionCartQuery request,
        string version,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        byte[]? currentVersion = await connection.QuerySingleOrDefaultAsync<byte[]>(
            new CommandDefinition(
                "SELECT RowVersion FROM [ordering].Carts WHERE Id = @CartId AND UserId = @ActorUserId",
                new { request.CartId, request.ActorUserId },
                cancellationToken: cancellationToken));
        return currentVersion is not null
            && string.Equals(Convert.ToBase64String(currentVersion), version, StringComparison.Ordinal);
    }
}
