using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CandidateSaving(
    Guid Key,
    Candidate Candidate,
    CandidateTarget Target,
    IReadOnlyList<CandidateTarget> Targets,
    int TargetQuantity,
    decimal DiscountPercent,
    long PreviewIncrementalSavingsMinorUnits,
    long IncrementalSavingsMinorUnits,
    long FinalPriceMinorUnits,
    long AdditionalSpendMinorUnits,
    long AdditionalPurchaseMinorUnits,
    Guid? ReasonDiscountId,
    CartDiscountSuggestionReasonResponse[] Reasons,
    IReadOnlyList<CandidateBenefit> Benefits,
    string SuggestionKind = CartDiscountSuggestionKinds.IndependentDiscount,
    long AdditionalPurchaseGrossMinorUnits = 0,
    long IncrementalSavingsGrossMinorUnits = 0,
    long CartPayableDeltaGrossMinorUnits = 0,
    long ExistingLinesIncrementalSavingsGrossMinorUnits = 0,
    long NewItemsDiscountGrossMinorUnits = 0,
    bool AmountsIncludeTax = false,
    CheckoutDiscountQuote? ProposedQuote = null,
    CheckoutDiscountQuote? BaselineQuote = null,
    long CurrentTaxMinorUnits = 0,
    long ProposedTaxMinorUnits = 0,
    long AdditionalTaxMinorUnits = 0,
    long CurrentPayableMinorUnits = 0,
    long ProposedPayableMinorUnits = 0,
    long AdditionalPayableMinorUnits = 0)
{
    internal static CandidateSaving FromPreview(
        CandidateTarget target,
        CartPricePreviewResult? currentPreview,
        CartPricePreviewResult? targetPreview)
    {
        decimal currentPercent = target.Candidate.IsExisting
            ? Math.Clamp(currentPreview?.DiscountPercent ?? 0m, 0m, 100m)
            : 0m;
        decimal targetPercent = Math.Clamp(targetPreview?.DiscountPercent ?? 0m, 0m, 100m);
        decimal taxPercent = target.Candidate.Facts.TaxPercent;
        long currentSubtotal = checked(
            TaxInclusivePricing.NetMinorUnits(target.Candidate.UnitPriceMinorUnits, taxPercent)
            * target.Candidate.CurrentQuantity);
        long targetSubtotal = checked(
            TaxInclusivePricing.NetMinorUnits(target.UnitPriceMinorUnits, taxPercent)
            * target.TargetQuantity);
        long currentSaving = CalculateSaving(currentSubtotal, currentPercent);
        long targetSaving = CalculateSaving(targetSubtotal, targetPercent);
        // Quote/suggestion identity must be unique per option in one request.
        // Cart line identity stays on Candidate.ItemId for allocations.
        return new CandidateSaving(
            Guid.NewGuid(),
            target.Candidate,
            target,
            [target],
            target.TargetQuantity,
            targetPercent,
            Math.Max(0, targetSaving - currentSaving),
            0,
            checked(targetSubtotal - targetSaving),
            Math.Max(0, checked(targetSubtotal - currentSubtotal)),
            Math.Max(0, checked(targetSubtotal - currentSubtotal)),
            target.CartonDiscountId,
            [],
            []);
    }

    internal static CandidateSaving FromCombo(ComboCandidateTarget combo)
    {
        CandidateTarget primary = combo.Targets
            .First(target => target.TargetQuantity != target.Candidate.CurrentQuantity);
        long currentSubtotal = combo.Targets.Sum(target => checked(
            TaxInclusivePricing.NetMinorUnits(
                target.Candidate.UnitPriceMinorUnits,
                target.Candidate.Facts.TaxPercent)
            * target.Candidate.CurrentQuantity));
        long targetSubtotal = combo.Targets.Sum(target => checked(
            TaxInclusivePricing.NetMinorUnits(
                target.UnitPriceMinorUnits,
                target.Candidate.Facts.TaxPercent)
            * target.TargetQuantity));
        long primarySubtotal = checked(
            TaxInclusivePricing.NetMinorUnits(
                primary.UnitPriceMinorUnits,
                primary.Candidate.Facts.TaxPercent)
            * primary.TargetQuantity);
        return new CandidateSaving(
            combo.AlternativeKey ?? combo.DiscountId,
            primary.Candidate,
            primary,
            combo.Targets,
            primary.TargetQuantity,
            0m,
            0,
            0,
            primarySubtotal,
            Math.Max(0, checked(targetSubtotal - currentSubtotal)),
            Math.Max(0, checked(targetSubtotal - currentSubtotal)),
            combo.DiscountId,
            [],
            []);
    }

    internal CandidateSaving WithQuote(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote,
        IReadOnlyList<Candidate> currentCandidates)
    {
        CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(targetQuote, baselineQuote);
        long targetLineDiscount = targetQuote.Applied
            .SelectMany(discount => discount.Allocations)
            .Where(allocation => allocation.ItemId == Candidate.ItemId)
            .Sum(allocation => allocation.AmountMinorUnits);
        long targetSubtotal = checked(
            TaxInclusivePricing.NetMinorUnits(
                Target.UnitPriceMinorUnits,
                Candidate.Facts.TaxPercent)
            * TargetQuantity);
        CandidateBenefit[] benefits = BuildBenefits(targetQuote, baselineQuote, currentCandidates);
        string suggestionKind = ClassifySuggestionKind(targetQuote, baselineQuote);
        CartDiscountSuggestionReasonResponse[] reasons = BuildReasons(
            targetQuote,
            baselineQuote,
            benefits,
            suggestionKind);
        DiscountSuggestionTaxAmounts.GrossBreakdown gross = CalculateGrossAmounts(
            targetQuote,
            baselineQuote);
        DiscountSuggestionQuoteTax.Breakdown currentTax = DiscountSuggestionQuoteTax.Calculate(
            baselineQuote,
            [.. currentCandidates.Select(candidate =>
                DiscountSuggestionQuoteTax.FromCandidate(
                    candidate,
                    candidate.CurrentQuantity,
                    candidate.UnitPriceMinorUnits))]);
        var targetItemIds = Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        DiscountSuggestionQuoteTax.Line[] proposedLines =
        [
            .. currentCandidates
                .Where(candidate => !targetItemIds.Contains(candidate.ItemId))
                .Select(candidate => DiscountSuggestionQuoteTax.FromCandidate(
                    candidate,
                    candidate.CurrentQuantity,
                    candidate.UnitPriceMinorUnits)),
            .. Targets.Select(target => DiscountSuggestionQuoteTax.FromCandidate(
                target.Candidate,
                target.TargetQuantity,
                target.UnitPriceMinorUnits))
        ];
        DiscountSuggestionQuoteTax.Breakdown proposedTax = DiscountSuggestionQuoteTax.Calculate(
            targetQuote,
            proposedLines);
        return this with
        {
            DiscountPercent = targetSubtotal <= 0
                ? 0m
                : decimal.Round(
                    Math.Clamp(targetLineDiscount * 100m / targetSubtotal, 0m, 100m),
                    2,
                    MidpointRounding.AwayFromZero),
            IncrementalSavingsMinorUnits = benefit.IncrementalSavingsMinorUnits,
            AdditionalSpendMinorUnits = benefit.AdditionalPayableMinorUnits,
            AdditionalPurchaseMinorUnits = CalculateAdditionalPurchaseMinorUnits(),
            FinalPriceMinorUnits = Math.Max(0, targetSubtotal - targetLineDiscount),
            Reasons = reasons,
            Benefits = benefits,
            SuggestionKind = suggestionKind,
            AdditionalPurchaseGrossMinorUnits = gross.AdditionalPurchaseGrossMinorUnits,
            IncrementalSavingsGrossMinorUnits = gross.IncrementalSavingsGrossMinorUnits,
            CartPayableDeltaGrossMinorUnits = gross.CartPayableDeltaGrossMinorUnits,
            ExistingLinesIncrementalSavingsGrossMinorUnits =
                gross.ExistingLinesIncrementalSavingsGrossMinorUnits,
            NewItemsDiscountGrossMinorUnits = gross.NewItemsDiscountGrossMinorUnits,
            AmountsIncludeTax = gross.AmountsIncludeTax,
            ProposedQuote = targetQuote,
            BaselineQuote = baselineQuote,
            CurrentTaxMinorUnits = currentTax.TaxMinorUnits,
            ProposedTaxMinorUnits = proposedTax.TaxMinorUnits,
            AdditionalTaxMinorUnits = proposedTax.TaxMinorUnits - currentTax.TaxMinorUnits,
            CurrentPayableMinorUnits = currentTax.PayableMinorUnits,
            ProposedPayableMinorUnits = proposedTax.PayableMinorUnits,
            AdditionalPayableMinorUnits = proposedTax.PayableMinorUnits - currentTax.PayableMinorUnits
        };
    }

    private string ClassifySuggestionKind(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote)
    {
        (Guid ItemId, bool IsExisting, decimal TaxPercent)[] lines =
        [
            .. Targets.Select(target => (
                target.Candidate.ItemId,
                target.Candidate.IsExisting || target.Candidate.CurrentQuantity > 0,
                target.Candidate.Facts.TaxPercent))
        ];
        IReadOnlyList<DiscountSuggestionKindClassifier.LineState> states =
            DiscountSuggestionKindClassifier.BuildLineStates(baselineQuote, targetQuote, lines);
        return DiscountSuggestionKindClassifier.Classify(states);
    }

    private DiscountSuggestionTaxAmounts.GrossBreakdown CalculateGrossAmounts(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote)
    {
        DiscountSuggestionTaxAmounts.AddedLine[] added =
        [
            .. Targets
                .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
                .Select(target => new DiscountSuggestionTaxAmounts.AddedLine(
                    target.UnitPriceMinorUnits,
                    target.TargetQuantity - target.Candidate.CurrentQuantity,
                    target.Candidate.Facts.TaxPercent))
        ];

        var baselineByItem = baselineQuote.Applied
            .SelectMany(discount => discount.Allocations)
            .GroupBy(allocation => allocation.ItemId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));
        var targetByItem = targetQuote.Applied
            .SelectMany(discount => discount.Allocations)
            .GroupBy(allocation => allocation.ItemId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

        DiscountSuggestionTaxAmounts.DiscountDeltaLine[] deltas =
        [
            .. Targets.Select(target => new DiscountSuggestionTaxAmounts.DiscountDeltaLine(
                target.Candidate.IsExisting || target.Candidate.CurrentQuantity > 0,
                target.Candidate.Facts.TaxPercent,
                baselineByItem.GetValueOrDefault(target.Candidate.ItemId),
                targetByItem.GetValueOrDefault(target.Candidate.ItemId)))
        ];

        return DiscountSuggestionTaxAmounts.Calculate(added, deltas);
    }

    /// <summary>
    /// Carton/combo options must improve their intended discount. Savings that
    /// only come from a different applied scheme do not confirm the option.
    /// When the quote applies a different tier than planned (e.g. pack jump),
    /// the option is not treated as reaching the planned nearer tier.
    /// </summary>
    internal bool IsConfirmedForIntendedDiscount()
    {
        if (Target.CartonDiscountId is Guid cartonDiscountId)
        {
            CartDiscountSuggestionReasonResponse? reason = Reasons.FirstOrDefault(
                item => item.DiscountId == cartonDiscountId);
            bool giftUnlocked = ProposedQuote?.VolumeRewards.Any(reward =>
                reward.DiscountId == cartonDiscountId
                && string.Equals(reward.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase)) == true;
            if (reason is null && !giftUnlocked)
            {
                return false;
            }

            // Display uses the quoted tier. A pack jump that reaches a higher
            // applied tier of the same scheme remains valid. Gift rewards can
            // apply with a zero cash amount.
            return giftUnlocked
                || reason?.TierPercent is not null
                || reason?.TierFixedAmountMinorUnits is not null
                || IncrementalSavingsMinorUnits > 0;
        }

        if (ReasonDiscountId is Guid intendedDiscountId)
        {
            return Reasons.Any(item => item.DiscountId == intendedDiscountId);
        }

        return Reasons.Length > 0;
    }

    private long CalculateAdditionalPurchaseMinorUnits() =>
        Targets
            .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
            .Sum(target => checked(
                TaxInclusivePricing.NetMinorUnits(
                    target.UnitPriceMinorUnits,
                    target.Candidate.Facts.TaxPercent)
                * (long)(target.TargetQuantity - target.Candidate.CurrentQuantity)));

    private CartDiscountSuggestionReasonResponse[] BuildReasons(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote,
        IReadOnlyList<CandidateBenefit> benefits,
        string suggestionKind)
    {
        CandidateTarget[] changedTargets = Targets
            .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
            .ToArray();
        CartDiscountSuggestionReasonProductResponse[] existingProducts = Targets
            .Where(target => target.Candidate.CurrentQuantity > 0)
            .Select(ToReasonProduct)
            .ToArray();
        CartDiscountSuggestionReasonProductResponse[] requiredProducts = changedTargets
            .Select(ToReasonProduct)
            .ToArray();
        Guid[] benefitProductIds = benefits
            .Select(benefit => benefit.ProductId)
            .Distinct()
            .ToArray();

        var baselineAllocations = baselineQuote.Applied
            .SelectMany(discount => discount.Allocations.Select(allocation =>
                (discount.DiscountId, allocation.ItemId, allocation.AmountMinorUnits)))
            .GroupBy(item => (item.DiscountId, item.ItemId))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

        return targetQuote.Applied
            .Select(discount => new
            {
                Discount = discount,
                IncreasedAllocations = discount.Allocations
                    .Where(allocation => allocation.AmountMinorUnits > baselineAllocations.GetValueOrDefault(
                        (discount.DiscountId, allocation.ItemId)))
                    .ToArray()
            })
            .Where(item => item.IncreasedAllocations.Length > 0)
            .Select(item =>
            {
                bool isCarton = Target.CartonDiscountId == item.Discount.DiscountId;
                bool isCombo = Target.CartonDiscountId is null && ReasonDiscountId == item.Discount.DiscountId;
                // Primary kind for UI grouping; keep carton/combo as detail when they apply.
                string type = suggestionKind == CartDiscountSuggestionKinds.NextTier
                    ? CartDiscountSuggestionReasonTypes.NextTier
                    : CartDiscountSuggestionReasonTypes.IndependentDiscount;
                if (isCarton && suggestionKind == CartDiscountSuggestionKinds.NextTier)
                {
                    type = CartDiscountSuggestionReasonTypes.CollectiveCondition;
                }
                else if (isCombo && suggestionKind == CartDiscountSuggestionKinds.NextTier)
                {
                    type = CartDiscountSuggestionReasonTypes.BasketCombo;
                }
                Guid[] actualBenefitProductIds = benefits
                    .Where(benefit => item.IncreasedAllocations.Any(allocation =>
                        Targets.Any(target => target.Candidate.ItemId == allocation.ItemId
                            && target.Offer.ProductId == benefit.ProductId)))
                    .Select(benefit => benefit.ProductId)
                    .Distinct()
                    .ToArray();
                CheckoutVolumeReward? volumeReward = targetQuote.VolumeRewards.FirstOrDefault(
                    reward => reward.DiscountId == item.Discount.DiscountId);
                return new CartDiscountSuggestionReasonResponse(
                    type,
                    item.Discount.DiscountId,
                    item.Discount.Name,
                    existingProducts,
                    requiredProducts,
                    actualBenefitProductIds.Length > 0 ? actualBenefitProductIds : benefitProductIds,
                    isCarton ? Target.CurrentCartonShare : null,
                    isCarton ? Target.TargetCartonShare : null,
                    isCarton ? item.Discount.AppliedTierPercent : null,
                    isCarton ? item.Discount.AppliedTierFixedAmountMinorUnits : null,
                    volumeReward?.TierId ?? Target.TierId,
                    volumeReward?.Basis ?? Target.CalculationBasis,
                    volumeReward?.RewardKind ?? Target.RewardKind,
                    existingProducts.Select(product => product.ProductId).Distinct().Count(),
                    Target.MinDistinctProducts,
                    Target.MaxDistinctProducts,
                    Target.MinDistinctProducts is int minDistinct
                        ? Math.Max(0, minDistinct - existingProducts.Select(product => product.ProductId).Distinct().Count())
                        : null);
            })
            .Concat(GiftReasons(targetQuote, baselineQuote, existingProducts, requiredProducts, benefitProductIds, suggestionKind))
            .ToArray();
    }

    internal bool HasNewlyUnlockedGift()
    {
        if (ProposedQuote is null || BaselineQuote is null)
        {
            return false;
        }

        HashSet<(Guid DiscountId, Guid TierId)> baseline =
        [
            .. BaselineQuote.VolumeRewards
                .Where(reward => string.Equals(reward.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase))
                .Select(reward => (reward.DiscountId, reward.TierId))
        ];
        return ProposedQuote.VolumeRewards.Any(reward =>
            string.Equals(reward.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase)
            && !baseline.Contains((reward.DiscountId, reward.TierId)));
    }

    private CartDiscountSuggestionReasonResponse[] GiftReasons(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote,
        CartDiscountSuggestionReasonProductResponse[] existingProducts,
        CartDiscountSuggestionReasonProductResponse[] requiredProducts,
        Guid[] benefitProductIds,
        string suggestionKind)
    {
        HashSet<Guid> appliedIds = [.. targetQuote.Applied.Select(discount => discount.DiscountId)];
        HashSet<(Guid DiscountId, Guid TierId)> baseline =
        [
            .. baselineQuote.VolumeRewards.Select(reward => (reward.DiscountId, reward.TierId))
        ];
        return
        [
            .. targetQuote.VolumeRewards
                .Where(reward =>
                    string.Equals(reward.RewardKind, "GiftChoice", StringComparison.OrdinalIgnoreCase)
                    && !appliedIds.Contains(reward.DiscountId)
                    && !baseline.Contains((reward.DiscountId, reward.TierId))
                    && (Target.CartonDiscountId is null || Target.CartonDiscountId == reward.DiscountId))
                .Select(reward => new CartDiscountSuggestionReasonResponse(
                    suggestionKind == CartDiscountSuggestionKinds.NextTier
                        ? CartDiscountSuggestionReasonTypes.NextTier
                        : CartDiscountSuggestionReasonTypes.IndependentDiscount,
                    reward.DiscountId,
                    string.IsNullOrWhiteSpace(reward.Name) ? Target.CartonDiscountName ?? string.Empty : reward.Name,
                    existingProducts,
                    requiredProducts,
                    benefitProductIds,
                    Target.CurrentCartonShare,
                    Target.TargetCartonShare,
                    null,
                    null,
                    reward.TierId,
                    reward.Basis,
                    reward.RewardKind))
        ];
    }

    private static CartDiscountSuggestionReasonProductResponse ToReasonProduct(
        CandidateTarget target) =>
        new(
            target.Offer.ProductId,
            target.Candidate.Facts.ProductName,
            target.Candidate.CurrentQuantity,
            target.TargetQuantity);

    private CandidateBenefit[] BuildBenefits(
        CheckoutDiscountQuote targetQuote,
        CheckoutDiscountQuote baselineQuote,
        IReadOnlyList<Candidate> currentCandidates)
    {
        var targetsByItemId = Targets.ToDictionary(target => target.Candidate.ItemId);
        var candidatesByItemId = currentCandidates
            .Where(candidate => !targetsByItemId.ContainsKey(candidate.ItemId))
            .Concat(Targets.Select(target => target.Candidate))
            .ToDictionary(candidate => candidate.ItemId);
        return targetQuote.Applied
            .SelectMany(discount => discount.Allocations
                .Where(allocation => allocation.AmountMinorUnits > 0)
                .Select(allocation => new
                {
                    allocation.ItemId,
                    allocation.AmountMinorUnits,
                    discount.Name
                }))
            .Where(allocation => candidatesByItemId.ContainsKey(allocation.ItemId))
            .GroupBy(allocation => allocation.ItemId)
            .Where(group => group.Sum(item => item.AmountMinorUnits)
                > baselineQuote.Applied
                    .SelectMany(discount => discount.Allocations)
                    .Where(allocation => allocation.ItemId == group.Key)
                    .Sum(allocation => allocation.AmountMinorUnits))
            .Select(group =>
            {
                Candidate candidate = candidatesByItemId[group.Key];
                CandidateTarget? target = targetsByItemId.GetValueOrDefault(candidate.ItemId);
                int quantity = target?.TargetQuantity ?? candidate.CurrentQuantity;
                long unitPrice = target?.UnitPriceMinorUnits ?? candidate.UnitPriceMinorUnits;
                long subtotal = checked(
                    TaxInclusivePricing.NetMinorUnits(unitPrice, candidate.Facts.TaxPercent)
                    * quantity);
                long discountAmount = group.Sum(item => item.AmountMinorUnits);
                decimal discountPercent = subtotal <= 0
                    ? 0m
                    : decimal.Round(
                        Math.Clamp(discountAmount * 100m / subtotal, 0m, 100m),
                        2,
                        MidpointRounding.AwayFromZero);
                return new CandidateBenefit(
                    candidate.Offer.ProductId,
                    candidate.Facts.ProductName,
                    discountPercent,
                    discountAmount,
                    group.Select(item => item.Name)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.Ordinal)
                        .ToArray());
            })
            .OrderByDescending(item => item.DiscountAmountMinorUnits)
            .ToArray();
    }

    private static long CalculateSaving(long subtotal, decimal percent) =>
        decimal.ToInt64(decimal.Round(
            subtotal * percent / 100m,
            0,
            MidpointRounding.AwayFromZero));
}
