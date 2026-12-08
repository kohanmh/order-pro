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
            DiscountLine seed = eligible[0];
            int missing;
            string message;
            if (VolumeQuantityPolicy.IsCarton(discount))
            {
                // Carton tiers are judged per product: only the seed product's own
                // eligible lines count toward its decimal carton threshold.
                DiscountLine[] own = eligible.Where(x => x.ProductId == seed.ProductId).ToArray();
                int ownQuantity = own.Sum(x => x.Quantity);
                decimal ownAmount = own.Sum(x => x.TotalMinorUnits);
                int? target = CartonTargetPieces(
                    discount,
                    candidate.Tiers,
                    ownQuantity,
                    seed.PiecesPerCarton,
                    ownAmount,
                    seed.UnitPriceMinorUnits);
                if (target is null || target.Value <= ownQuantity)
                {
                    continue;
                }

                missing = target.Value - ownQuantity;
                message = $"{discount.Name}: {missing} عدد دیگر";
            }
            else
            {
                missing = next is null
                    ? Math.Max(0, discount.MinimumQuantity - quantity)
                    : (int)Math.Max(0, (next.MinQuantity ?? 0) - quantity);
                message = next is null
                    ? $"{discount.Name}: {missing} {VolumeQuantityPolicy.PersianUnit(discount)} دیگر"
                    : $"{discount.Name}: {VolumeQuantityPolicy.NextStepHint(discount, candidate.Tiers, quantity, amount)}";
            }

            if (missing <= 0)
            {
                continue;
            }
            int addedPieces = AddedPieces(missing);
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

            output.Add(new DiscountDiscoveryHint(discount.Id, discount.Name, message, 0, missing));
        }

        return Result.Success();
    }

    private static int? CartonTargetPieces(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int quantity,
        int piecesPerCarton,
        decimal amount,
        long unitPriceMinorUnits)
    {
        if (piecesPerCarton <= 0)
        {
            return null;
        }

        if (tiers.Count == 0)
        {
            if (VolumeQuantityPolicy.MeetsSchemeMinimum(discount, quantity, piecesPerCarton))
            {
                return null;
            }

            long pieces = (long)discount.MinimumQuantity * piecesPerCarton;
            return pieces > int.MaxValue ? null : (int)pieces;
        }

        return tiers
            .Select(tier => (Tier: tier, Pieces: VolumeQuantityPolicy.FirstPiecesForTierMinimum(discount, tier, piecesPerCarton)))
            .Where(x => x.Pieces is { } pieces
                && pieces > quantity
                && VolumeQuantityPolicy.QualifiesTier(
                    discount,
                    x.Tier,
                    pieces,
                    piecesPerCarton,
                    amount + (pieces - quantity) * unitPriceMinorUnits))
            .OrderBy(x => x.Pieces)
            .Select(x => x.Pieces)
            .FirstOrDefault();
    }

    private static int AddedPieces(int missing) => missing;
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
