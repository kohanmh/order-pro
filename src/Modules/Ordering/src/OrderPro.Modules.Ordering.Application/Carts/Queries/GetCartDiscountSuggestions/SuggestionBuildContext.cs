using System.Diagnostics;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record SuggestionBuildContext(
    GetCartDiscountSuggestionsQuery Request,
    CartScope Scope,
    CurrentCartItem[] CurrentItems,
    long CartMs,
    Stopwatch Stopwatch);
