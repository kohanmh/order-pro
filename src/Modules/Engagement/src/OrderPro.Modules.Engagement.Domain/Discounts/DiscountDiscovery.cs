using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Globalization;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountDiscoveryHint(
    Guid DiscountId,
    string Name,
    string Message,
    long MissingAmountMinorUnits,
    int MissingQuantity);

public static class DiscountDiscoveryPolicy
{
    public static IReadOnlyList<DiscountCandidate> ProductSchemes(
        IEnumerable<DiscountCandidate> candidates,
        Guid productId,
        IReadOnlySet<Guid> categoryIds,
        DateTime atUtc) =>
        candidates
            .Where(x => x.Scheme.IsRunning(atUtc) && !x.Scheme.RequiresCode
                && x.Scheme.Category != DiscountCategory.Product
                && x.Scheme.Category != DiscountCategory.Payment)
            .Where(x => x.Scheme.Category != DiscountCategory.Cart || x.ProductIds.Count > 0 || x.CategoryIds.Count > 0)
            .Where(x => x.Scheme.Category == DiscountCategory.Volume
                ? DiscountEngine.MatchesProductOrVolumeTarget(x, productId, categoryIds)
                : (x.ProductIds.Count == 0 || x.ProductIds.Contains(productId))
                    && (x.CategoryIds.Count == 0 || x.CategoryIds.Overlaps(categoryIds)))
            .OrderByDescending(x => x.Scheme.Priority)
            .ThenBy(x => x.Scheme.Id)
            .ToArray();

    public static Result<IReadOnlyList<DiscountDiscoveryHint>> Hints(
        IReadOnlyList<DiscountLine> lines,
        DiscountAudience audience,
        IEnumerable<DiscountCandidate> candidates,
        DateTime atUtc)
    {
        if (lines.Count == 0)
        {
            return Array.Empty<DiscountDiscoveryHint>();
        }

        var output = new List<DiscountDiscoveryHint>();
        long subtotal = lines.Sum(x => x.TotalMinorUnits);
        DiscountCandidate[] available = candidates
            .Where(x => x.Scheme.IsRunning(atUtc) && !x.Scheme.RequiresCode && DiscountAudiencePolicy.Matches(x, audience))
            .ToArray();

        foreach (DiscountCandidate candidate in available)
        {
            Discount discount = candidate.Scheme;
            if (discount.Category == DiscountCategory.Volume)
            {
                Result volumeHints = AddVolumeHints(lines, audience, available, candidate, discount, output, atUtc);
                if (volumeHints.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<DiscountDiscoveryHint>>(volumeHints.Error);
                }
            }
            else if (discount.Category == DiscountCategory.Cart && subtotal < discount.MinimumCartAmount)
            {
                long missing = checked((long)Math.Ceiling(discount.MinimumCartAmount - subtotal));
                output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, $"{discount.Name}: مبلغ سبد را افزایش دهید", missing, 0));
            }
            else if (discount.Category == DiscountCategory.Combo
                && discount.ComboRules is ComboDiscountRules rules)
            {
                ComboQualification progress = rules.Evaluate(lines.Where(line =>
                    (candidate.VendorIds.Count == 0
                        || line.VendorId is Guid vendorId && candidate.VendorIds.Contains(vendorId))
                    && (candidate.CategoryIds.Count == 0 || line.CategoryIds.Overlaps(candidate.CategoryIds))));
                if (!progress.IsEligible)
                {
                    string message = progress.AboveMaximum
                        || progress.Products.Any(product => product.IsRequired && product.Status == ComboProductConditionStatus.ReduceQuantity)
                        ? "شرایط تعداد کالاهای طرح را بررسی کنید"
                        : "کالاهای واجد شرایط طرح را تکمیل کنید";
                    output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, $"{discount.Name}: {message}", 0, 0));
                }
            }
            else if (discount.Category == DiscountCategory.Combo && candidate.ProductIds.Except(lines.Select(x => x.ProductId)).Any())
            {
                output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, $"{discount.Name}: کالاهای باقی\u200Cماندهٔ طرح را اضافه کنید", 0, 0));
            }
        }

        return output.Take(6).ToArray();
    }

    private static Result AddVolumeHints(
        IReadOnlyList<DiscountLine> lines,
        DiscountAudience audience,
        DiscountCandidate[] available,
        DiscountCandidate candidate,
        Discount discount,
        List<DiscountDiscoveryHint> output,
        DateTime atUtc)
    {
        foreach (IGrouping<Guid?, DiscountLine> group in lines.GroupBy(x => x.VendorId))
        {
            if (candidate.VendorIds.Count > 0 && (!group.Key.HasValue || !candidate.VendorIds.Contains(group.Key.Value)))
            {
                continue;
            }

            DiscountLine[] groupLines = group.ToArray();
            DiscountLine[] eligible = groupLines
                .Where(x => DiscountEngine.VolumeSchemeContains(candidate, x.ProductId))
                .ToArray();
            if (eligible.Length == 0)
            {
                continue;
            }

            VolumeTierEligibility[] evaluations =
            [
                .. candidate.Tiers
                    .OrderBy(tier => tier.TierOrder)
                    .ThenBy(tier => tier.Id)
                    .Select(tier => VolumeTierEligibilityEvaluator.Evaluate(discount.Id, tier, eligible))
            ];
            VolumeTierEligibility? winner = VolumeTierSelector.SelectWinner(evaluations);
            VolumeTierEligibility? next = evaluations
                .Where(item => !item.IsEligible && !item.ExceededMaximum && (winner is null || item.TierOrder > winner.TierOrder))
                .OrderBy(item => item.TierOrder)
                .FirstOrDefault();
            if (next is null || next.RemainingValue <= 0)
            {
                continue;
            }

            DiscountLine seed = eligible[0];
            int missing = MissingPieces(next, seed);
            if (missing <= 0)
            {
                continue;
            }

            string unit = BasisUnit(next.CalculationBasis);
            string message = $"{discount.Name}: {missing} {unit} دیگر";
            DiscountLine[] future = groupLines
                .Select(x => x.ItemId == seed.ItemId ? x with { Quantity = checked(x.Quantity + missing) } : x)
                .ToArray();
            Result<DiscountEvaluation> before = DiscountEngine.Evaluate(groupLines, audience, available, atUtc);
            if (before.IsFailure)
            {
                return Result.Failure(before.Error);
            }

            Result<DiscountEvaluation> after = DiscountEngine.Evaluate(future, audience, available, atUtc);
            if (after.IsFailure)
            {
                return Result.Failure(after.Error);
            }

            long beforeScheme = before.Value.Applied.FirstOrDefault(x => x.DiscountId == discount.Id)?.AmountMinorUnits ?? 0;
            long afterScheme = after.Value.Applied.FirstOrDefault(x => x.DiscountId == discount.Id)?.AmountMinorUnits ?? 0;
            if (after.Value.DiscountMinorUnits <= before.Value.DiscountMinorUnits || afterScheme <= beforeScheme)
            {
                continue;
            }

            output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, message, 0, missing));
        }

        return Result.Success();
    }

    private static int MissingPieces(VolumeTierEligibility next, DiscountLine seed)
    {
        if (next.CalculationBasis == VolumeCalculationBasis.Amount)
        {
            return seed.UnitPriceMinorUnits <= 0
                ? 0
                : (int)decimal.Ceiling(next.RemainingValue / seed.UnitPriceMinorUnits);
        }

        if (next.CalculationBasis == VolumeCalculationBasis.Carton)
        {
            return seed.PiecesPerCarton <= 0
                ? 0
                : (int)decimal.Ceiling(next.RemainingValue * seed.PiecesPerCarton);
        }

        if (next.CalculationBasis == VolumeCalculationBasis.None)
        {
            return Math.Max(1, next.MissingDistinctProducts);
        }

        return (int)decimal.Ceiling(next.RemainingValue);
    }

    private static string BasisUnit(VolumeCalculationBasis basis)
    {
        if (basis == VolumeCalculationBasis.Carton)
        {
            return "کارتن";
        }

        if (basis == VolumeCalculationBasis.Amount)
        {
            return "ریال";
        }

        return basis == VolumeCalculationBasis.None ? "کالای متفاوت" : "عدد";
    }
}

public sealed record DiscountValuePresentation(string Text, string Tooltip);

public static class DiscountValuePresenter
{
    public static DiscountValuePresentation Present(
        PromotionValueKind kind,
        decimal headerValue,
        IReadOnlyCollection<decimal> tierValues)
    {
        string header = Format(kind, headerValue);
        if (tierValues.Count == 0)
        {
            return new DiscountValuePresentation(header, string.Empty);
        }

        decimal[] ordered = tierValues.Distinct().Order().ToArray();
        string text = ordered.Length == 1
            ? Format(kind, ordered[0])
            : $"{Format(kind, ordered[0])} تا {Format(kind, ordered[^1])}";
        return new DiscountValuePresentation(
            $"{text} · {tierValues.Count.ToString(CultureInfo.InvariantCulture)} پله",
            $"مقدار سرآیند: {header}");
    }

    private static string Format(PromotionValueKind kind, decimal value) =>
        kind == PromotionValueKind.Percent
            ? $"{value.ToString("0.############################", CultureInfo.InvariantCulture)}٪"
            : $"{value.ToString("N0", CultureInfo.InvariantCulture)} ریال";
}
