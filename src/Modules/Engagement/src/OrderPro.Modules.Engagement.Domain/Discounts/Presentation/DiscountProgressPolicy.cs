namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountProgressPolicy
{
    public static LadderProgress? Calculate(
        DiscountCandidate candidate,
        int productQuantity,
        int piecesPerCarton,
        long cartSubtotalMinorUnits,
        IReadOnlySet<Guid> cartProductIds)
    {
        _ = productQuantity;
        _ = piecesPerCarton;
        return candidate.Scheme.Category switch
        {
            DiscountCategory.Cart => Cart(candidate.Scheme, cartSubtotalMinorUnits),
            DiscountCategory.Combo when candidate.Scheme.ComboRules is null =>
                Combo(candidate.Scheme, candidate.ProductIds, cartProductIds),
            _ => null
        };
    }

    private static LadderProgress Cart(Discount discount, long subtotal)
    {
        long current = Math.Max(0, subtotal);
        long target = decimal.ToInt64(decimal.Ceiling(Math.Max(0, discount.MinimumCartAmount)));
        string reward = Reward(discount);
        if (target == 0)
        {
            return new LadderProgress(false, true, DiscountProgressMetrics.None, current, "ریال", null, reward, 0, 100, reward);
        }

        bool active = current >= target;
        long remaining = Math.Max(0, target - current);
        return new LadderProgress(
            true,
            active,
            DiscountProgressMetrics.Amount,
            current,
            "ریال",
            target,
            reward,
            remaining,
            active ? 100 : Percent(current, target),
            active ? reward : string.Empty);
    }

    private static LadderProgress Combo(
        Discount discount,
        IReadOnlySet<Guid> requiredProductIds,
        IReadOnlySet<Guid> cartProductIds)
    {
        string reward = Reward(discount);
        if (requiredProductIds.Count == 0)
        {
            return new LadderProgress(false, true, DiscountProgressMetrics.None, 0, "کالا", null, reward, 0, 100, reward);
        }

        int current = requiredProductIds.Count(cartProductIds.Contains);
        int target = requiredProductIds.Count;
        bool active = current >= target;
        return new LadderProgress(
            true,
            active,
            DiscountProgressMetrics.Items,
            current,
            "کالا",
            target,
            reward,
            Math.Max(0, target - current),
            active ? 100 : Percent(current, target),
            active ? reward : string.Empty);
    }

    private static int Percent(long current, long target) =>
        target <= 0
            ? 100
            : Math.Min(99, (int)decimal.Floor(Math.Max(0, current) * 100m / target));

    private static string Reward(Discount discount) =>
        $"{discount.Value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";
}
