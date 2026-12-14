namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CandidateBenefit(
    Guid ProductId,
    string ProductName,
    decimal DiscountPercent,
    long DiscountAmountMinorUnits,
    IReadOnlyList<string> DiscountNames);
