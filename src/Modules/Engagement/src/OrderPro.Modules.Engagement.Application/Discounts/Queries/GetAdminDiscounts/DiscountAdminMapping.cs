using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal static class DiscountAdminMapping
{
    public static DiscountAdminResponse ToResponse(
        DiscountDataRow row,
        IReadOnlyList<DiscountTierDataRow> tiers)
    {
        DiscountValuePresentation display = DiscountValuePresenter.Present(
            row.ValueKind,
            row.Value,
            tiers.Select(x => x.Value).ToArray());

        return new DiscountAdminResponse(
            row.Id,
            row.Name,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.CreatedAtUtc,
            row.Code,
            row.Category.ToString(),
            row.ValueKind.ToString(),
            row.Value,
            display.Text,
            display.Tooltip,
            row.MinimumCartAmount,
            row.MaximumDiscountAmount,
            row.MinimumQuantity,
            row.IsExclusive,
            row.RequiresCode,
            row.Priority,
            row.UsageLimit,
            row.UsageCount,
            row.ReservedUsageCount,
            row.MaximumDiscountedQuantity,
            row.DiscountedQuantity,
            row.QuantityUnit.ToString(),
            row.PaymentMethodId,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.TargetingJson,
            tiers.Select(x => new DiscountTierAdminResponse(
                x.MinQuantity,
                x.MaxQuantity,
                x.MinAmount,
                x.MaxAmount,
                x.Value)).ToArray(),
            row.OutsourceId,
            row.OutsourceProductDiscountGroupId);
    }
}
