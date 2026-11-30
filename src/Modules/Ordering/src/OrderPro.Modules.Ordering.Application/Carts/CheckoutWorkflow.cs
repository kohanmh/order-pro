using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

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
        IVendorBranchLookupClient vendorBranches,
        string bearer,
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

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches =
            await vendorBranches.GetByIdsAsync(ids, bearer, cancellationToken);

        foreach (Guid id in ids)
        {
            if (!branches.TryGetValue(id, out VendorBranchLookupItem? branch) || !branch.IsActive)
            {
                return Result.Failure(CartErrors.VendorBranchInactive);
            }
        }

        return Result.Success();
    }

    public static async Task<Result<CheckoutContext>> PrepareAsync(
        Cart cart,
        IReadOnlyList<CartItem> items,
        ICustomerRuleClient customerRules,
        ICatalogRuleClient catalogRules,
        IPricingQuoteClient pricing,
        string bearer,
        DateTime now,
        CancellationToken cancellationToken)
    {
        Result itemsValid = CartPricing.ValidateItems(items, now);
        if (itemsValid.IsFailure)
        {
            return Result.Failure<CheckoutContext>(itemsValid.Error);
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            cart.CustomerId,
            cart.StoreId,
            bearer,
            cancellationToken);

        if (audience.IsFailure)
        {
            return Result.Failure<CheckoutContext>(audience.Error);
        }

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> factResults =
            await catalogRules.GetManyAsync(
                [.. items.Select(x => x.ProductId).Distinct()],
                cart.CustomerId,
                cart.StoreId,
                bearer,
                cancellationToken);

        if (factResults.IsFailure)
        {
            return Result.Failure<CheckoutContext>(factResults.Error);
        }

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> facts = CheckoutPreflightPolicy.IndexComplete(
            items.Select(x => x.ProductId),
            factResults.Value.Values,
            x => x.ProductId);

        if (facts.IsFailure)
        {
            return Result.Failure<CheckoutContext>(facts.Error);
        }

        VerifiedQuoteRequest[] quoteRequests =
        [
            .. items.Select(item => new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)).Distinct()
        ];
        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CheckoutContext>(OrderingErrors.CatalogStoreRequired);
        }

        Result<IReadOnlyList<VerifiedQuote>> quoteResults = await pricing.ResolveManyAsync(
            cart.CustomerId,
            storeId,
            quoteRequests,
            bearer,
            cancellationToken);

        if (quoteResults.IsFailure)
        {
            return Result.Failure<CheckoutContext>(quoteResults.Error);
        }

        if (quoteResults.Value.Count != quoteRequests.Length
            || quoteResults.Value.Where((quote, index) =>
                    quote.VendorProductId != quoteRequests[index].VendorProductId).Any())
        {
            return Result.Failure<CheckoutContext>(OrderingErrors.PricingQuoteFailed);
        }

        var quotesByPair = quoteResults.Value
            .Zip(quoteRequests)
            .ToDictionary(pair => pair.Second, pair => pair.First);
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
            Audience = audience.Value,
            Facts = facts.Value,
            LiveQuotes = liveQuotes,
            QuotesByVendorProduct = quoteMap.Value,
            QuoteLines = quoteLines,
            SnapshotFingerprint = CartPricing.ItemsFingerprint(items)
        };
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
}
