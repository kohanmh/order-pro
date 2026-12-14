using System.Linq.Expressions;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountWindowPolicy
{
    public static bool IsRunning(Discount discount, DateTime atUtc) =>
        discount.IsActive
        && (!discount.StartsAtUtc.HasValue || discount.StartsAtUtc <= atUtc)
        && (!discount.EndsAtUtc.HasValue || discount.EndsAtUtc >= atUtc);

    public static Expression<Func<Discount, bool>> RunningAt(DateTime atUtc) => discount =>
        discount.IsActive
        && (!discount.StartsAtUtc.HasValue || discount.StartsAtUtc <= atUtc)
        && (!discount.EndsAtUtc.HasValue || discount.EndsAtUtc >= atUtc);
}
