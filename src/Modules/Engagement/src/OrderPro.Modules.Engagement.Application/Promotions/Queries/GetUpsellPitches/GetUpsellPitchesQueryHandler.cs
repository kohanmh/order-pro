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
            // Upsell lines carry no pieces-per-carton, so a carton-unit scheme cannot be
            // pitched honestly here; cart suggestions cover that path instead.
            .Where(x => x.Scheme.Category == DiscountCategory.Volume
                && !VolumeQuantityPolicy.IsCarton(x.Scheme))
            .Select(x => new UpsellScheme(
                x.Scheme.Id,
                x.Scheme.Name,
                x.Scheme.Category,
                x.Scheme.ValueKind,
                x.Scheme.Value,
                checked((long)x.Scheme.MaximumDiscountAmount),
                x.Scheme.MinimumQuantity,
                x.ProductIds,
                x.Tiers.Select(t => new UpsellTier((int)(t.MinQuantity ?? 0), t.Value)).ToArray(),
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
