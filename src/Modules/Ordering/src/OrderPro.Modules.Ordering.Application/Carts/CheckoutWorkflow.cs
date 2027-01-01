using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CheckoutWorkflow
{
    public static Result<IReadOnlyList<CartItem>> SelectItems(
        IEnumerable<CartItem> items,
        Guid? vendorId,
        Guid? vendorBranchId = null)
    {
        IReadOnlyList<CartItem> ordered = items.OrderBy(x => x.Id).ToArray();
        Guid? branch = vendorBranchId is Guid id && id != Guid.Empty ? id : null;
        Guid? vendor = vendorId is Guid value && value != Guid.Empty ? value : null;

        if (branch is Guid selectedBranch)
        {
            CartItem[] byBranch = ordered.Where(x => x.VendorBranchId == selectedBranch).ToArray();
            if (byBranch.Length > 0)
            {
                return Result.Success<IReadOnlyList<CartItem>>(byBranch);
            }

            return CheckoutScope.Select(ordered, x => x.VendorId, vendor ?? selectedBranch);
        }

        if (vendor is Guid selectedVendor)
        {
            return CheckoutScope.Select(ordered, x => x.VendorId, selectedVendor);
        }

        return Result.Success<IReadOnlyList<CartItem>>(ordered);
    }

    public static async Task<Result> EnsureVendorBranchesActiveAsync(
        IReadOnlyList<CartItem> items,
        IPricingQueryApi pricing,
        CancellationToken cancellationToken)
    {
        Guid[] ids =
        [
            .. items
                .Select(item => item.VendorBranchId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];

        if (ids.Length == 0)
        {
            return Result.Success();
        }

        var branches = (await pricing.LookupVendorBranchesAsync(ids, cancellationToken))
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (Guid id in ids)
        {
            if (!branches.TryGetValue(id, out PricingVendorBranchLookup? branch) || !branch.IsActive)
            {
                return Result.Failure(CartErrors.VendorBranchInactive);
            }
        }

        return Result.Success();
    }

    public static async Task<Result> EnsureVendorBranchesActiveAsync(
        IReadOnlyList<CartItem> items,
        IVendorBranchLookupClient lookup,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] ids =
        [
            .. items
                .Select(item => item.VendorBranchId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];

        if (ids.Length == 0)
        {
            return Result.Success();
        }

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await lookup.GetByIdsAsync(
            ids,
            accessToken,
            cancellationToken);

        return ids.All(id => branches.TryGetValue(id, out VendorBranchLookupItem? branch) && branch.IsActive)
            ? Result.Success()
            : Result.Failure(CartErrors.VendorBranchInactive);
    }

    public static async Task<Result<CheckoutContext>> PrepareAsync(
        Cart cart,
        IReadOnlyList<CartItem> items,
        ICustomerStoreAccessApi customers,
        Guid actorUserId,
        ICatalogPromotionApi catalog,
        IPricingQueryApi pricing,
        string bearer,
        DateTime now,
        CancellationToken cancellationToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false)
    {
        Result itemsValid = CartPricing.ValidateItems(items, now);
        if (itemsValid.IsFailure)
        {
            return Result.Failure<CheckoutContext>(itemsValid.Error);
        }

        CustomerDiscountAudienceLookup audienceLookup = await customers.GetDiscountAudienceAsync(
            actorUserId,
            cart.CustomerId,
            cart.StoreId,
            delegated: false,
            cancellationToken);
        if (!audienceLookup.Succeeded || audienceLookup.Audience is null)
        {
            return Result.Failure<CheckoutContext>(OrderingErrors.CustomerFactsFailed);
        }

        CustomerDiscountFacts audience = Map(audienceLookup.Audience);

        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CheckoutContext>(OrderingErrors.CatalogStoreRequired);
        }

        Result<IReadOnlyList<CatalogProductDiscountFacts>> catalogFacts =
            await CatalogDiscountFactsBatch.LoadAsync(
                catalog,
                [.. items.Select(x => x.ProductId)],
                cart.CustomerId,
                storeId,
                actorUserId,
                cancellationToken);

        if (catalogFacts.IsFailure)
        {
            return Result.Failure<CheckoutContext>(catalogFacts.Error);
        }

        IReadOnlyDictionary<Guid, CatalogDiscountFacts> factResults = catalogFacts.Value
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => Map(group.First()));

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> facts = CheckoutPreflightPolicy.IndexComplete(
            items.Select(x => x.ProductId),
            factResults.Values,
            x => x.ProductId);

        if (facts.IsFailure)
        {
            return Result.Failure<CheckoutContext>(facts.Error);
        }

        PricingVerifiedOfferRequest[] quoteRequests =
        [
            .. items.Select(item => new PricingVerifiedOfferRequest(item.VendorProductId, item.Quantity)).Distinct()
        ];

        Result<IReadOnlyList<PricingVerifiedOffer>> offerResults = await pricing.ResolveVerifiedOffersAsync(
            cart.CustomerId,
            storeId,
            quoteRequests,
            bearer,
            pricingUserId,
            isVisitorSession,
            cancellationToken);

        if (offerResults.IsFailure)
        {
            return Result.Failure<CheckoutContext>(offerResults.Error);
        }

        VerifiedQuote[] quoteResults = [.. offerResults.Value.Select(Map)];
        if (quoteResults.Length != quoteRequests.Length
            || quoteResults.Where((quote, index) =>
                    quote.VendorProductId != quoteRequests[index].VendorProductId).Any())
        {
            return Result.Failure<CheckoutContext>(OrderingErrors.PricingQuoteFailed);
        }

        var quotesByPair = quoteResults
            .Zip(quoteRequests)
            .ToDictionary(
                pair => new VerifiedQuoteRequest(pair.Second.VendorProductId, pair.Second.Quantity),
                pair => pair.First);
        VerifiedQuote[] liveQuotes =
        [
            .. items.Select(item => quotesByPair[new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)])
        ];
        for (int i = 0; i < items.Count; i++)
        {
            Result live = CartPricing.ValidateLiveQuote(items[i], liveQuotes[i]);
            if (live.IsFailure)
            {
                return Result.Failure<CheckoutContext>(live.Error);
            }
        }

        Result<IReadOnlyDictionary<Guid, VerifiedQuote>> quoteMap = CheckoutPreflightPolicy.IndexComplete(
            items.Select(x => x.VendorProductId),
            liveQuotes,
            x => x.VendorProductId);

        if (quoteMap.IsFailure)
        {
            return Result.Failure<CheckoutContext>(quoteMap.Error);
        }

        DiscountQuoteLine[] quoteLines = items.Select(x =>
        {
            CatalogDiscountFacts fact = facts.Value[x.ProductId];
            // List/cart unit is tax-inclusive when TaxPercent > 0; Engagement discounts on net.
            long unitForQuote = TaxInclusivePricing.NetMinorUnits(x.UnitPriceMinorUnits, fact.TaxPercent);
            return new DiscountQuoteLine(
                x.Id,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                unitForQuote,
                fact.PiecesPerCarton,
                fact.CategoryIds,
                x.VendorBranchId);
        }).ToArray();

        return new CheckoutContext
        {
            Cart = cart,
            Items = items,
            Audience = audience,
            Facts = facts.Value,
            LiveQuotes = liveQuotes,
            QuotesByVendorProduct = quoteMap.Value,
            QuoteLines = quoteLines,
            SnapshotFingerprint = CartPricing.ItemsFingerprint(items)
        };
    }

    public static async Task<Result<IReadOnlyList<VerifiedQuote>>> RecheckLivePricesAsync(
        Cart cart,
        IReadOnlyList<CartItem> items,
        IPricingOfferApi pricing,
        string bearer,
        CancellationToken cancellationToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false)
    {
        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.CatalogStoreRequired);
        }

        PricingVerifiedOfferRequest[] quoteRequests =
        [
            .. items.Select(item => new PricingVerifiedOfferRequest(item.VendorProductId, item.Quantity)).Distinct()
        ];
        Result<IReadOnlyList<PricingVerifiedOffer>> offerResults = await pricing.ResolveVerifiedOffersAsync(
            cart.CustomerId,
            storeId,
            quoteRequests,
            bearer,
            pricingUserId,
            isVisitorSession,
            cancellationToken);
        if (offerResults.IsFailure)
        {
            return Result.Failure<IReadOnlyList<VerifiedQuote>>(offerResults.Error);
        }

        VerifiedQuote[] quoteResults = [.. offerResults.Value.Select(Map)];
        if (quoteResults.Length != quoteRequests.Length
            || quoteResults.Where((quote, index) =>
                    quote.VendorProductId != quoteRequests[index].VendorProductId).Any())
        {
            return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
        }

        var quotesByPair = quoteResults
            .Zip(quoteRequests)
            .ToDictionary(
                pair => new VerifiedQuoteRequest(pair.Second.VendorProductId, pair.Second.Quantity),
                pair => pair.First);
        VerifiedQuote[] liveQuotes =
        [
            .. items.Select(item => quotesByPair[new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)])
        ];
        foreach (int index in Enumerable.Range(0, items.Count))
        {
            Result live = CartPricing.ValidateLiveQuote(items[index], liveQuotes[index]);
            if (live.IsFailure)
            {
                return Result.Failure<IReadOnlyList<VerifiedQuote>>(live.Error);
            }
        }

        return liveQuotes;
    }

    public static Result ValidateOptionalMethods(
        CheckoutContext context,
        IReadOnlyList<PaymentMethod> payments,
        IReadOnlyList<DeliveryMethod> deliveries,
        Guid? paymentMethodId,
        Guid? deliveryMethodId)
    {
        if (paymentMethodId.HasValue && deliveryMethodId.HasValue)
        {
            Result<Guid> payment = CheckoutMethodResolver.ResolvePayment(payments, paymentMethodId);
            if (payment.IsFailure)
            {
                return Result.Failure(payment.Error);
            }

            Result<Guid> delivery = CheckoutMethodResolver.ResolveDelivery(deliveries, deliveryMethodId);
            if (delivery.IsFailure)
            {
                return Result.Failure(delivery.Error);
            }

            Result products = CartPricing.ValidateMethodRestrictions(context.Facts.Values, payment.Value, delivery.Value);
            if (products.IsFailure)
            {
                return products;
            }

            Result audience = CartPricing.ValidateAudienceMethodRestrictions(
                context.Audience,
                payment.Value,
                delivery.Value);

            if (audience.IsFailure)
            {
                return audience;
            }

            return CartPricing.ValidateVendorMethodRestrictions(context.LiveQuotes, payment.Value, delivery.Value);
        }

        if (paymentMethodId.HasValue)
        {
            Result<Guid> payment = CheckoutMethodResolver.ResolvePayment(payments, paymentMethodId);
            return payment.IsFailure
                ? Result.Failure(payment.Error)
                : CartPricing.ValidatePaymentOnly(context.Audience, context.Facts.Values.ToArray(), context.LiveQuotes, payment.Value);
        }

        if (deliveryMethodId.HasValue)
        {
            Result<Guid> delivery = CheckoutMethodResolver.ResolveDelivery(deliveries, deliveryMethodId);
            return delivery.IsFailure
                ? Result.Failure(delivery.Error)
                : CartPricing.ValidateDeliveryOnly(context.Audience, context.Facts.Values.ToArray(), context.LiveQuotes, delivery.Value);
        }

        return Result.Success();
    }

    private static CustomerDiscountFacts Map(CustomerDiscountAudience audience) =>
        new(
            audience.CustomerId,
            audience.StoreId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            audience.AllowedPaymentMethodIds,
            audience.AllowedDeliveryMethodIds,
            audience.DeliveryAddressSnapshot,
            audience.RecipientName,
            audience.RecipientPhone,
            audience.CustomerName,
            audience.StoreName,
            audience.CustomerNationalCode,
            audience.CustomerEconomicCode,
            audience.CustomerAddress,
            audience.CustomerPostalCode,
            audience.StoreAddress);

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
}
