using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartQuoteApplier
{
    public static Result<CartItem> Apply(
        ICartCommandRepository carts,
        Cart cart,
        CartItem? existing,
        VerifiedQuote quote,
        CatalogDiscountFacts facts,
        int quantity)
    {
        Result<long> minor = CartPricing.ToMinorUnits(quote.SellPrice, quote.Currency);
        if (minor.IsFailure)
        {
            return Result.Failure<CartItem>(minor.Error);
        }

        if (existing is null)
        {
            Result<CartItem> created = CartItem.Create(
                cart.Id,
                quote.ProductId,
                quote.VendorProductId,
                quote.VendorId,
                quote.VendorBranchId,
                quote.PriceId,
                quantity,
                minor.Value,
                quote.Currency,
                quote.PricedAtUtc,
                quote.ValidFromUtc,
                quote.ValidUntilUtc,
                facts.MinOrderQuantity,
                facts.MaxOrderQuantity,
                facts.PackSize,
                CartPricing.EffectiveMinimumQuantity(facts, quote));

            if (created.IsFailure)
            {
                return created;
            }

            cart.AddItem(created.Value);
            carts.InsertItem(created.Value);
            return created.Value;
        }

        if (existing.VendorId != quote.VendorId)
        {
            return Result.Failure<CartItem>(CartErrors.VendorChanged);
        }

        Result replaced = existing.ReplaceQuote(
            quantity,
            quote.PriceId,
            minor.Value,
            quote.Currency,
            quote.PricedAtUtc,
            quote.ValidFromUtc,
            quote.ValidUntilUtc,
            facts.MinOrderQuantity,
            facts.MaxOrderQuantity,
            facts.PackSize,
            CartPricing.EffectiveMinimumQuantity(facts, quote));

        return replaced.IsFailure ? Result.Failure<CartItem>(replaced.Error) : existing;
    }
}
