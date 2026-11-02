using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CustomerBenefit(
    long IncrementalSavingsMinorUnits,
    long AdditionalPayableMinorUnits,
    decimal SavingsRate);

internal static class CustomerBenefitPolicy
{
    internal static CustomerBenefit Calculate(
        CheckoutDiscountQuote target,
        CheckoutDiscountQuote baseline)
    {
        long savings = Math.Max(0, target.DiscountMinorUnits - baseline.DiscountMinorUnits);
        long payable = Math.Max(0, target.TotalMinorUnits - baseline.TotalMinorUnits);
        decimal rate = payable <= 0 ? savings : (decimal)savings / payable;
        return new CustomerBenefit(savings, payable, rate);
    }
}
