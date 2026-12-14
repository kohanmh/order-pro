namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class CouponValidationPolicy
{
    public static CouponValidation Validate(string? code, IEnumerable<Discount> discounts, DateTime atUtc)
    {
        string normalized = (code ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return new CouponValidation(false, null, "Coupon code is required.");
        }

        Discount? match = discounts.FirstOrDefault(x =>
            x.IsRunning(atUtc) && string.Equals(x.Code, normalized, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? new CouponValidation(false, null, "Coupon is invalid or expired.")
            : new CouponValidation(true, match.Id, $"{match.Name} is valid.");
    }
}
