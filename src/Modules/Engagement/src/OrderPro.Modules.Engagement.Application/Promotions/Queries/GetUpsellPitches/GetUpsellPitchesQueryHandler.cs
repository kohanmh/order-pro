using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetUpsellPitches;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: new DiscountSchemeScope(
                    [.. lines.Select(line => line.ProductId)],
                    [],
                    null,
                    [],
                    [],
                    [],
                    FilterAudienceCategories: false,
                    PublicAudienceOnly: true),
                cancellationToken: cancellationToken);
        UpsellScheme[] schemes = candidates
            .Where(x => x.Scheme.Category == DiscountCategory.Volume
                && x.Tiers.Count > 0
                && x.Tiers.All(tier => tier.CalculationBasis == VolumeCalculationBasis.Unit && tier.ProductIds.Count > 0))
            .Select(x => new UpsellScheme(
                x.Scheme.Id,
                x.Scheme.Name,
                x.Scheme.Category,
                x.Scheme.ValueKind,
                x.Scheme.Value,
                checked((long)x.Scheme.MaximumDiscountAmount),
                (int)decimal.Ceiling(x.Tiers.Min(tier => tier.ThresholdFrom ?? 0m)),
                x.ProductIds,
                [.. x.Tiers.OrderBy(tier => tier.TierOrder).Select(t => new UpsellTier((int)decimal.Ceiling(t.ThresholdFrom ?? 0m), t.Value))],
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
