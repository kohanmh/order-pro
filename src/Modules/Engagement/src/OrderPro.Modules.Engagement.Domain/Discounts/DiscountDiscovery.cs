using System.Globalization;
using OrderPro.BuildingBlocks.Domain;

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
            .Where(x => x.Scheme.IsRunning(atUtc) && !x.Scheme.RequiresCode && DiscountEngine.AudienceMatches(x, audience))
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
                .Where(x => DiscountEngine.MatchesProductOrVolumeTarget(candidate, x.ProductId, x.CategoryIds))
                .ToArray();
            if (eligible.Length == 0)
            {
                continue;
            }

            int quantity = VolumeQuantityPolicy.Count(discount, eligible);
            decimal amount = eligible.Sum(x => x.TotalMinorUnits);
            DiscountTier? next = candidate.Tiers.Count > 0
                ? VolumeQuantityPolicy.NextTier(candidate.Tiers, quantity, amount)
                : null;
            int missing = next is null
                ? Math.Max(0, discount.MinimumQuantity - quantity)
                : Math.Max(0, next.MinQuantity - quantity);
            if (missing <= 0)
            {
                continue;
            }

            DiscountLine seed = eligible[0];
            int addedPieces = AddedPieces(discount, seed, missing);
            if (addedPieces <= 0)
            {
                continue;
            }

            DiscountLine[] future = groupLines
                .Select(x => x.ItemId == seed.ItemId ? x with { Quantity = checked(x.Quantity + addedPieces) } : x)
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

            string message = next is null
                ? $"{discount.Name}: {missing} {VolumeQuantityPolicy.PersianUnit(discount)} دیگر"
                : $"{discount.Name}: {VolumeQuantityPolicy.NextStepHint(discount, candidate.Tiers, quantity, amount)}";
            output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, message, 0, missing));
        }

        return Result.Success();
    }

    private static int AddedPieces(Discount discount, DiscountLine seed, int missing)
    {
        if (discount.QuantityUnit != DiscountQuantityUnit.Box)
        {
            return missing;
        }

        return seed.PiecesPerCarton > 0 ? missing * seed.PiecesPerCarton : 0;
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
