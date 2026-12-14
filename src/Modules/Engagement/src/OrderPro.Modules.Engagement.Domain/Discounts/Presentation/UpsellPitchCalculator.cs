namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class UpsellPitchCalculator
{
    public static IReadOnlyList<UpsellPitch> Calculate(
        IEnumerable<UpsellLine> lines,
        IEnumerable<UpsellScheme> schemes,
        DateTime? evaluatedAtUtc = null)
    {
        var output = new List<UpsellPitch>();
        DateTime now = evaluatedAtUtc ?? DateTime.UtcNow;
        foreach (UpsellLine line in lines)
        {
            foreach (UpsellScheme scheme in schemes.Where(x =>
                x.Category == DiscountCategory.Volume
                && (x.ProductIds.Count == 0 || x.ProductIds.Contains(line.ProductId))))
            {
                UpsellTier[] steps = VolumeSteps(scheme);
                UpsellTier? target = steps.FirstOrDefault(x => x.MinimumQuantity > line.Quantity);
                if (target is null)
                {
                    continue;
                }

                UpsellTier? current = steps.LastOrDefault(x => x.MinimumQuantity <= line.Quantity);
                long nominal = scheme.ValueKind == PromotionValueKind.Percent
                    ? checked((long)decimal.Round(
                        line.UnitPriceMinorUnits * target.MinimumQuantity * Math.Min(100, target.Value) / 100m,
                        0,
                        MidpointRounding.AwayFromZero))
                    : checked((long)target.Value);
                long saving = scheme.MaximumDiscountMinorUnits > 0
                    ? Math.Min(nominal, scheme.MaximumDiscountMinorUnits)
                    : nominal;
                DateTime normalExpiry = now.AddHours(48);
                DateTime expiry = scheme.EndsAtUtc.HasValue && scheme.EndsAtUtc < normalExpiry
                    ? scheme.EndsAtUtc.Value
                    : normalExpiry;
                output.Add(new UpsellPitch(
                    line.ProductId,
                    line.ProductName,
                    line.Quantity,
                    target.MinimumQuantity,
                    target.MinimumQuantity - line.Quantity,
                    Reward(scheme.ValueKind, current?.Value),
                    Reward(scheme.ValueKind, target.Value),
                    saving,
                    expiry));
            }
        }

        return output.OrderBy(x => x.AdditionalQuantity).ThenBy(x => x.ProductName, StringComparer.Ordinal).ToArray();
    }

    private static UpsellTier[] VolumeSteps(UpsellScheme scheme)
    {
        if (scheme.Tiers.Count > 0)
        {
            return scheme.Tiers.OrderBy(x => x.MinimumQuantity).ToArray();
        }

        return scheme.MinimumQuantity > 0
            ? [new UpsellTier(scheme.MinimumQuantity, scheme.Value)]
            : [];
    }

    private static string Reward(PromotionValueKind kind, decimal? value)
    {
        if (!value.HasValue)
        {
            return string.Empty;
        }

        string suffix = kind == PromotionValueKind.Percent ? "%" : " IRR";
        return $"{value.Value:0.##}{suffix}";
    }
}
