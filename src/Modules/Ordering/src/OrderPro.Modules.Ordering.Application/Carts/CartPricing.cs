using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartPricing
{
    public static Result<long> ToMinorUnits(decimal amount, string currency)
    {
        if (!string.Equals(currency, "IRR", StringComparison.Ordinal))
        {
            return Result.Failure<long>(CartErrors.UnsupportedCurrency);
        }

        if (decimal.Truncate(amount) != amount || amount < 0 || amount > long.MaxValue)
        {
            return Result.Failure<long>(CartErrors.AmountNotRepresentable);
        }

        return decimal.ToInt64(amount);
    }

    public static Result ValidateQuantity(CatalogDiscountFacts facts, VerifiedQuote quote, int quantity)
    {
        int minimum = EffectiveMinimumQuantity(facts, quote);
        string? error = CartQuantityPolicy.Error(quantity, minimum, facts.MaxOrderQuantity, facts.PackSize);
        if (error is null)
        {
            return Result.Success();
        }

        return Result.Failure(Error.Problem("Carts.InvalidQuantity", error));
    }

    public static int EffectiveMinimumQuantity(CatalogDiscountFacts facts, VerifiedQuote quote) =>
        quote.OfferMinimumQuantity is > 0
            ? quote.OfferMinimumQuantity.Value
            : facts.MinOrderQuantity;

    public static Result<int> RoundToPack(int quantity, int pack)
    {
        if (pack < 1)
        {
            return Result.Failure<int>(CartErrors.InvalidQuantity);
        }

        int rounded = (quantity + pack - 1) / pack;
        return checked(rounded * pack);
    }

    /// <summary>
    /// Add keeps the requested amount. The requested amount is not raised to the minimum
    /// and is not rounded to the pack. The combined line quantity is validated afterwards.
    /// </summary>
    public static Result<int> CombineAddedQuantity(
        int existingQuantity,
        int addedQuantity,
        CatalogDiscountFacts facts,
        VerifiedQuote quote)
    {
        if (addedQuantity < 1 || facts.PackSize < 1 || addedQuantity % facts.PackSize != 0)
        {
            string packError = $"تعداد باید مضربی از {facts.PackSize} باشد";
            return Result.Failure<int>(Error.Problem("Carts.InvalidQuantity", packError));
        }

        int combined;
        try
        {
            combined = checked(existingQuantity + addedQuantity);
        }
        catch (OverflowException)
        {
            return Result.Failure<int>(CartErrors.InvalidQuantity);
        }

        if (existingQuantity == 0)
        {
            Result first = ValidateQuantity(facts, quote, combined);
            if (first.IsFailure)
            {
                return Result.Failure<int>(first.Error);
            }
        }

        return combined;
    }

    public static Result ValidateItems(IReadOnlyList<CartItem> items, DateTime now)
    {
        if (items.Count == 0)
        {
            return Result.Failure(CartErrors.Empty);
        }

        if (items.Any(x => x.VendorId == Guid.Empty))
        {
            return Result.Failure(CartErrors.OfferSnapshotIncomplete);
        }

        if (items.Any(x => !x.IsQuoteValid(now)))
        {
            return Result.Failure(CartErrors.PriceExpired);
        }

        if (items.Select(x => x.Currency).Distinct(StringComparer.Ordinal).Count() != 1)
        {
            return Result.Failure(CartErrors.CartCurrencyMismatch);
        }

        return Result.Success();
    }

    public static Result ValidateLiveQuote(CartItem item, VerifiedQuote quote)
    {
        Result<long> minor = ToMinorUnits(quote.SellPrice, quote.Currency);
        if (minor.IsFailure)
        {
            return Result.Failure(minor.Error);
        }

        if (item.ProductId != quote.ProductId
            || item.VendorProductId != quote.VendorProductId
            || item.VendorId != quote.VendorId
            || item.VendorBranchId != quote.VendorBranchId
            || item.PriceId != quote.PriceId
            || item.UnitPriceMinorUnits != minor.Value
            || !string.Equals(item.Currency, quote.Currency, StringComparison.Ordinal)
            || item.PriceValidUntilUtc != quote.ValidUntilUtc)
        {
            return Result.Failure(CartErrors.PriceChanged);
        }

        bool catalogFallback = item.PriceId == Guid.Empty
            && quote.PriceId == Guid.Empty
            && string.Equals(quote.PricingSource, "base_price", StringComparison.OrdinalIgnoreCase);
        if (!catalogFallback && item.PriceValidFromUtc != quote.ValidFromUtc)
        {
            return Result.Failure(CartErrors.PriceChanged);
        }

        return Result.Success();
    }

    public static Result ValidateMethodRestrictions(
        IEnumerable<CatalogDiscountFacts> facts,
        Guid payment,
        Guid delivery)
    {
        foreach (CatalogDiscountFacts fact in facts)
        {
            if (fact.AllowedPaymentMethodIds is not null && !fact.AllowedPaymentMethodIds.Contains(payment))
            {
                return Result.Failure(OrderingErrors.PaymentNotAllowedForProducts);
            }

            if (fact.AllowedDeliveryMethodIds is not null && !fact.AllowedDeliveryMethodIds.Contains(delivery))
            {
                return Result.Failure(OrderingErrors.DeliveryNotAllowedForProducts);
            }
        }

        return Result.Success();
    }

    public static Result ValidateAudienceMethodRestrictions(
        CustomerDiscountFacts facts,
        Guid payment,
        Guid delivery)
    {
        if (facts.AllowedPaymentMethodIds is not null && !facts.AllowedPaymentMethodIds.Contains(payment))
        {
            return Result.Failure(OrderingErrors.PaymentNotAllowedForStore);
        }

        if (facts.AllowedDeliveryMethodIds is not null && !facts.AllowedDeliveryMethodIds.Contains(delivery))
        {
            return Result.Failure(OrderingErrors.DeliveryNotAllowedForStore);
        }

        return Result.Success();
    }

    public static Result ValidateVendorMethodRestrictions(
        IEnumerable<VerifiedQuote> quotes,
        Guid payment,
        Guid delivery)
    {
        foreach (VerifiedQuote quote in quotes)
        {
            if (quote.SupportedPaymentMethodIds is not null && !quote.SupportedPaymentMethodIds.Contains(payment))
            {
                return Result.Failure(OrderingErrors.PaymentNotSupportedByVendor);
            }

            if (quote.SupportedDeliveryMethodIds is not null && !quote.SupportedDeliveryMethodIds.Contains(delivery))
            {
                return Result.Failure(OrderingErrors.DeliveryNotSupportedByVendor);
            }
        }

        return Result.Success();
    }

    public static Result ValidatePaymentOnly(
        CustomerDiscountFacts audience,
        IReadOnlyList<CatalogDiscountFacts> facts,
        IReadOnlyList<VerifiedQuote> quotes,
        Guid payment)
    {
        if (audience.AllowedPaymentMethodIds is not null && !audience.AllowedPaymentMethodIds.Contains(payment))
        {
            return Result.Failure(OrderingErrors.PaymentNotAllowedForStore);
        }

        if (facts.Any(x => x.AllowedPaymentMethodIds is not null && !x.AllowedPaymentMethodIds.Contains(payment)))
        {
            return Result.Failure(OrderingErrors.PaymentNotAllowedForProducts);
        }

        if (quotes.Any(x => x.SupportedPaymentMethodIds is not null && !x.SupportedPaymentMethodIds.Contains(payment)))
        {
            return Result.Failure(OrderingErrors.PaymentNotSupportedByVendor);
        }

        return Result.Success();
    }

    public static Result ValidateDeliveryOnly(
        CustomerDiscountFacts audience,
        IReadOnlyList<CatalogDiscountFacts> facts,
        IReadOnlyList<VerifiedQuote> quotes,
        Guid delivery)
    {
        if (audience.AllowedDeliveryMethodIds is not null && !audience.AllowedDeliveryMethodIds.Contains(delivery))
        {
            return Result.Failure(OrderingErrors.DeliveryNotAllowedForStore);
        }

        if (facts.Any(x => x.AllowedDeliveryMethodIds is not null && !x.AllowedDeliveryMethodIds.Contains(delivery)))
        {
            return Result.Failure(OrderingErrors.DeliveryNotAllowedForProducts);
        }

        if (quotes.Any(x => x.SupportedDeliveryMethodIds is not null && !x.SupportedDeliveryMethodIds.Contains(delivery)))
        {
            return Result.Failure(OrderingErrors.DeliveryNotSupportedByVendor);
        }

        return Result.Success();
    }

    public static string ItemsFingerprint(IEnumerable<CartItem> items) =>
        OrderingIdempotency.SnapshotFingerprint(
            items.OrderBy(x => x.Id).Select(x => new
            {
                x.Id,
                x.ProductId,
                x.VendorProductId,
                x.VendorId,
                x.VendorBranchId,
                x.PriceId,
                x.Quantity,
                x.ProductMinimumQuantity,
                x.ProductMaximumQuantity,
                x.PackSize,
                x.OfferMinimumQuantity,
                x.UnitPriceMinorUnits,
                x.Currency,
                x.PricedAtUtc,
                x.PriceValidFromUtc,
                x.PriceValidUntilUtc,
                Version = RowVersionParser.ToBase64(x.RowVersion)
            }).ToArray());

    public static bool IsSkippableOfferError(Error error) =>
        error.Description is "price_not_found"
            or "pricing_quote_failed"
            or "resource_not_found"
            or "catalog_discount_facts_failed"
            or "order_quantity_invalid"
            or "pricing_amount_not_representable"
            or "unsupported_cart_currency"
        || CartQuantityPolicy.IsValidationError(error.Description);
}
