using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;

internal static class SuggestionApplyErrors
{
    public static readonly Error ProductUnavailable = OrderingErrors.SuggestionProductUnavailable;

    public static Error FromSkip(string? reason)
    {
        string value = reason ?? string.Empty;
        if (value.Contains("Stock", StringComparison.OrdinalIgnoreCase)
            || value.Contains("موجودی", StringComparison.Ordinal)
            || value.Contains(CartErrors.OutOfStock.Code, StringComparison.OrdinalIgnoreCase)
            || value.Contains(CartErrors.InsufficientStock.Code, StringComparison.OrdinalIgnoreCase))
        {
            return OrderingErrors.SuggestionStockInsufficient;
        }

        if (value.Contains("Price", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Quote", StringComparison.OrdinalIgnoreCase)
            || value.Contains("قیمت", StringComparison.Ordinal))
        {
            return OrderingErrors.SuggestionPriceChanged;
        }

        if (value.Contains("Quantity", StringComparison.OrdinalIgnoreCase)
            || value.Contains("تعداد", StringComparison.Ordinal))
        {
            return OrderingErrors.SuggestionInvalidQuantity;
        }

        return OrderingErrors.SuggestionProductUnavailable;
    }
}
