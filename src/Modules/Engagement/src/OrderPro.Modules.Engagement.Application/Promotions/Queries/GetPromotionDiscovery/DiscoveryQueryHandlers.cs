using System.Globalization;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

internal sealed class GetPromotionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetPromotionsQuery, IReadOnlyList<PromotionDiscoveryResponse>>
{
    public async Task<Result<IReadOnlyList<PromotionDiscoveryResponse>>> Handle(
        GetPromotionsQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        DateTime soon = now.AddDays(3);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        PromotionDiscoveryResponse[] items = candidates
            .Where(CanonicalTargeting.HasUniversalAudience)
            .Select(x => PromotionDiscoveryMapper.ToResponse(x, soon))
            .ToArray();
        return items;
    }
}

internal sealed class GetDiscountHintsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetDiscountHintsQuery, IReadOnlyList<DiscountHintResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountHintResponse>>> Handle(
        GetDiscountHintsQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        long subtotalMinor = Math.Max(0, request.SubtotalMinorUnits);
        int quantity = Math.Max(0, request.Quantity);
        decimal subtotal = subtotalMinor / 100m;
        DiscountHintResponse[] items = candidates
            .Where(CanonicalTargeting.HasUniversalAudience)
            .Select(x =>
            {
                DiscountTier[] ladder = x.Tiers.ToArray();
                DiscountTier? next = VolumeQuantityPolicy.NextTier(ladder, quantity, subtotal);
                int missingQuantity = next is null
                    ? Math.Max(0, x.Scheme.MinimumQuantity - quantity)
                    : Math.Max(0, next.MinQuantity - quantity);
                string message = ladder.Length > 0
                    ? VolumeQuantityPolicy.NextStepHint(x.Scheme, ladder, quantity, subtotal) ?? string.Empty
                    : DiscoveryText.Hint(x.Scheme, subtotal, quantity);
                return new DiscountHintResponse(
                    x.Scheme.Id,
                    x.Scheme.Name,
                    message,
                    Math.Max(0, (long)Math.Ceiling((x.Scheme.MinimumCartAmount - subtotal) * 100m)),
                    missingQuantity);
            })
            .Where(x => x.MissingAmountMinorUnits > 0 || x.MissingQuantity > 0)
            .Take(6)
            .ToArray();
        return items;
    }
}

internal sealed class GetProductSchemesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetProductSchemesQuery, IReadOnlyList<PromotionDiscoveryResponse>>
{
    public async Task<Result<IReadOnlyList<PromotionDiscoveryResponse>>> Handle(
        GetProductSchemesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(DiscountErrors.InvalidPreview);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            []);
        PromotionDiscoveryResponse[] items = DiscountDiscoveryPolicy
            .ProductSchemes(candidates, request.ProductId, (request.CategoryIds ?? []).ToHashSet(), now)
            .Where(x => DiscountEngine.AudienceMatches(x, audience))
            .Select(x =>
            {
                LadderProgress? progress = DiscountProgressPolicy.Calculate(
                    x,
                    Math.Max(0, request.Quantity),
                    Math.Max(0, request.PiecesPerCarton),
                    Math.Max(0, request.CartSubtotalMinorUnits),
                    request.CartProductIds.ToHashSet());
                LadderProgressResponse? progressResponse = progress is null
                    ? null
                    : new LadderProgressResponse(
                        progress.ShowProgress,
                        progress.IsActive,
                        progress.Metric,
                        progress.CountedQuantity,
                        progress.UnitLabel,
                        progress.TargetQuantity,
                        progress.TargetLabel,
                        progress.RemainingQuantity,
                        progress.ProgressPercent,
                        progress.ActiveLabel);
                return PromotionDiscoveryMapper.ToResponse(
                    x,
                    now.AddDays(3),
                    progressResponse,
                    endingSoonOverride: false);
            })
            .ToArray();
        return items;
    }
}

internal sealed class GetDetailedDiscountHintsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetDetailedDiscountHintsQuery, IReadOnlyList<DiscountHintResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountHintResponse>>> Handle(
        GetDetailedDiscountHintsQuery request,
        CancellationToken cancellationToken)
    {
        QuoteDiscountsInput input = request.Input;
        IReadOnlyList<QuoteDiscountLine> lines = input.Lines ?? [];
        if (lines.Count > 500)
        {
            return Result.Failure<IReadOnlyList<DiscountHintResponse>>(DiscountErrors.InvalidQuoteSize);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        DiscountLine[] engineLines = lines
            .Select(x => new DiscountLine(
                x.ItemId,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                x.UnitPriceMinorUnits,
                x.PiecesPerCarton,
                (x.CategoryIds ?? []).ToHashSet()))
            .ToArray();
        var audience = new DiscountAudience(
            input.CustomerId,
            (input.CustomerCategoryIds ?? []).ToHashSet(),
            (input.StoreCategoryIds ?? []).ToHashSet(),
            null,
            []);
        Result<IReadOnlyList<DiscountDiscoveryHint>> hints =
            DiscountDiscoveryPolicy.Hints(engineLines, audience, candidates, now);
        if (hints.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DiscountHintResponse>>(hints.Error);
        }

        return hints.Value
            .Select(x => new DiscountHintResponse(
                x.DiscountId,
                x.Name,
                x.Message,
                x.MissingAmountMinorUnits,
                x.MissingQuantity))
            .ToArray();
    }
}

internal sealed class PreviewProductPriceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<PreviewProductPriceQuery, ProductPricePreviewResponse>
{
    public async Task<Result<ProductPricePreviewResponse>> Handle(
        PreviewProductPriceQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            []);
        Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
            request.ProductId,
            request.UnitPriceMinorUnits,
            request.Quantity,
            request.PiecesPerCarton,
            (request.CategoryIds ?? []).ToHashSet(),
            audience,
            candidates,
            now,
            request.VendorId);
        if (preview.IsFailure)
        {
            return Result.Failure<ProductPricePreviewResponse>(preview.Error);
        }

        ProductPricePreview value = preview.Value;
        return new ProductPricePreviewResponse(
            value.HasDiscount,
            value.OriginalPriceMinorUnits,
            value.FinalPriceMinorUnits,
            value.DiscountAmountMinorUnits,
            value.DiscountPercent,
            value.Quantity,
            value.HasTimedDiscount,
            value.ExpiresAtUtc,
            value.AppliedDiscountNames,
            value.SuggestedQuantity,
            value.LineDiscountAmountMinorUnits,
            value.MaxMarginPercent);
    }
}

internal sealed class PreviewProductPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<PreviewProductPricesQuery, IReadOnlyList<ProductPricePreviewItemResponse>>
{
    public async Task<Result<IReadOnlyList<ProductPricePreviewItemResponse>>> Handle(
        PreviewProductPricesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PreviewProductPriceItem> items = request.Items ?? [];
        if (items.Count > 100
            || items.Any(item => item.ProductId == Guid.Empty
                || item.UnitPriceMinorUnits < 0
                || item.Quantity <= 0
                || item.PiecesPerCarton <= 0))
        {
            return Result.Failure<IReadOnlyList<ProductPricePreviewItemResponse>>(DiscountErrors.InvalidPreview);
        }

        if (items.Count == 0)
        {
            return Array.Empty<ProductPricePreviewItemResponse>();
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        IReadOnlyList<DiscountCandidate> loadedCandidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: couponCodes.Count == 0);
        DiscountCandidate[] candidates = loadedCandidates
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .ToArray();
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            couponCodes.ToArray());

        var results = new List<ProductPricePreviewItemResponse>(items.Count);
        foreach (PreviewProductPriceItem item in items)
        {
            Result<ProductPricePreview> preview = ProductPricePreviewPolicy.Preview(
                item.ProductId,
                item.UnitPriceMinorUnits,
                item.Quantity,
                item.PiecesPerCarton,
                (item.CategoryIds ?? []).ToHashSet(),
                audience,
                candidates,
                now,
                item.VendorId ?? request.VendorId);
            if (preview.IsFailure)
            {
                return Result.Failure<IReadOnlyList<ProductPricePreviewItemResponse>>(preview.Error);
            }

            ProductPricePreview value = preview.Value;
            results.Add(new ProductPricePreviewItemResponse(
                item.ProductId,
                value.HasDiscount,
                value.OriginalPriceMinorUnits,
                value.FinalPriceMinorUnits,
                value.DiscountAmountMinorUnits,
                value.DiscountPercent,
                value.Quantity,
                value.HasTimedDiscount,
                value.ExpiresAtUtc,
                value.AppliedDiscountNames,
                value.SuggestedQuantity,
                item.ItemId,
                value.LineDiscountAmountMinorUnits,
                value.MaxMarginPercent));
        }

        return results;
    }
}

internal sealed class GetAmazingProductCandidatesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetAmazingProductCandidatesQuery, AmazingProductCandidatesResponse>
{
    public async Task<Result<AmazingProductCandidatesResponse>> Handle(
        GetAmazingProductCandidatesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty)
        {
            return Result.Failure<AmazingProductCandidatesResponse>(DiscountErrors.InvalidPreview);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: couponCodes.Count == 0);
        var audience = new DiscountAudience(
            request.CustomerId,
            (request.CustomerCategoryIds ?? []).ToHashSet(),
            (request.StoreCategoryIds ?? []).ToHashSet(),
            null,
            couponCodes.ToArray());
        Guid[] ids = candidates
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .Where(x => x.Scheme.Category is DiscountCategory.Product
                or DiscountCategory.Volume
                or DiscountCategory.Combo)
            .Where(x => DiscountEngine.AudienceMatches(x, audience))
            .SelectMany(candidate => candidate.ProductIds.Select(productId => new
            {
                ProductId = productId,
                PotentialValue = Math.Max(
                    candidate.Scheme.Value,
                    candidate.Tiers.Count == 0 ? 0 : candidate.Tiers.Max(tier => tier.Value)),
                candidate.Scheme.MaximumDiscountAmount,
                candidate.Scheme.EndsAtUtc
            }))
            .GroupBy(item => item.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                PotentialValue = group.Max(item => item.PotentialValue),
                MaximumDiscountAmount = group.Max(item => item.MaximumDiscountAmount),
                EndsAtUtc = group.Min(item => item.EndsAtUtc)
            })
            .OrderByDescending(item => item.PotentialValue)
            .ThenByDescending(item => item.MaximumDiscountAmount)
            .ThenBy(item => item.EndsAtUtc ?? DateTime.MaxValue)
            .ThenBy(item => item.ProductId)
            .Take(100)
            .Select(item => item.ProductId)
            .ToArray();
        AmazingComboCandidateResponse[] comboCandidates = candidates
            .Where(candidate => CouponCodePolicy.IsAvailable(candidate, couponCodes))
            .Where(candidate => candidate.Scheme.Category == DiscountCategory.Combo)
            .Where(candidate => DiscountEngine.AudienceMatches(candidate, audience))
            .Select(candidate => new AmazingComboCandidateResponse(
                candidate.Scheme.Id,
                candidate.Scheme.Name,
                candidate.ProductIds
                    .Select(productId => new AmazingComboProductResponse(
                        productId,
                        Math.Max(0, candidate.ProductQuantities?.GetValueOrDefault(productId) ?? 0)))
                    .ToArray()))
            .Where(candidate => candidate.Products.Count > 0)
            .ToArray();
        return new AmazingProductCandidatesResponse(ids, comboCandidates);
    }
}

internal static class CouponCodePolicy
{
    internal static HashSet<string> Normalize(IReadOnlyList<string>? couponCodes) =>
        (couponCodes ?? [])
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);

    internal static bool IsAvailable(
        DiscountCandidate candidate,
        IReadOnlySet<string> couponCodes) =>
        !candidate.Scheme.RequiresCode
        || couponCodes.Contains(candidate.Scheme.Code.Trim().ToUpperInvariant());
}

internal sealed class ValidateCouponQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ValidateCouponQuery, CouponValidationResponse>
{
    public async Task<Result<CouponValidationResponse>> Handle(
        ValidateCouponQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        string sql =
            $"""
            SELECT {DiscountSchemeLoader.DiscountColumns}
            FROM [engagement].Discounts AS d;
            """;
        List<DiscountDataRow> rows = (await connection.QueryAsync<DiscountDataRow>(sql)).AsList();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.AttachCandidatesAsync(connection, rows);
        CouponValidation value = CouponValidationPolicy.Validate(
            request.Code,
            candidates.Select(x => x.Scheme),
            now);
        return new CouponValidationResponse(value.Valid, value.DiscountId, value.Message);
    }
}

internal sealed class GetUpsellPitchesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetUpsellPitchesQuery, IReadOnlyList<UpsellPitchResponse>>
{
    public async Task<Result<IReadOnlyList<UpsellPitchResponse>>> Handle(
        GetUpsellPitchesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<UpsellPitchLineInput> lines = request.Lines ?? [];
        if (lines.Count is 0 or > 500
            || lines.Any(x => x.ProductId == Guid.Empty
                || string.IsNullOrWhiteSpace(x.ProductName)
                || x.Quantity <= 0
                || x.UnitPriceMinorUnits < 0))
        {
            return Result.Failure<IReadOnlyList<UpsellPitchResponse>>(DiscountErrors.InvalidLines);
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(connection, now, excludeRequiresCode: true);
        UpsellScheme[] schemes = candidates
            .Where(x => x.Scheme.Category == DiscountCategory.Volume)
            .Select(x => new UpsellScheme(
                x.Scheme.Id,
                x.Scheme.Name,
                x.Scheme.Category,
                x.Scheme.ValueKind,
                x.Scheme.Value,
                checked((long)x.Scheme.MaximumDiscountAmount),
                x.Scheme.MinimumQuantity,
                x.ProductIds,
                x.Tiers.Select(t => new UpsellTier(t.MinQuantity, t.Value)).ToArray(),
                x.Scheme.EndsAtUtc))
            .ToArray();
        UpsellPitch[] pitches = UpsellPitchCalculator.Calculate(
            lines.Select(x => new UpsellLine(x.ProductId, x.ProductName, x.Quantity, x.UnitPriceMinorUnits)),
            schemes,
            now)
            .ToArray();
        return pitches
            .Select(x => new UpsellPitchResponse(
                x.ProductId,
                x.ProductName,
                x.UsualQuantity,
                x.TargetQuantity,
                x.AdditionalQuantity,
                x.CurrentReward,
                x.TargetReward,
                x.EstimatedSavingMinorUnits,
                x.ExpiresAtUtc))
            .ToArray();
    }
}

internal static class DiscoveryText
{
    public static string Describe(Discount discount, IReadOnlyList<DiscountTier>? tiers = null) =>
        discount.Category switch
        {
            DiscountCategory.Payment => $"{FormatRate(discount.Value)}{Unit(discount)} discount for the selected payment method",
            DiscountCategory.Volume => VolumeQuantityPolicy.Describe(discount, tiers ?? []),
            DiscountCategory.Combo => $"Bundle discount: {FormatRate(discount.Value)}{Unit(discount)}",
            _ => $"{FormatRate(discount.Value)}{Unit(discount)} discount"
        };

    public static string Hint(Discount discount, decimal subtotal, int quantity)
    {
        if (discount.MinimumCartAmount > subtotal)
        {
            return $"Add {FormatRate(discount.MinimumCartAmount - subtotal)} more to unlock {discount.Name}";
        }

        if (discount.MinimumQuantity > quantity)
        {
            return $"Add {discount.MinimumQuantity - quantity} more units to unlock {discount.Name}";
        }

        return string.Empty;
    }

    private static string FormatRate(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Unit(Discount discount) =>
        discount.ValueKind == PromotionValueKind.Percent ? "%" : " currency units";
}
