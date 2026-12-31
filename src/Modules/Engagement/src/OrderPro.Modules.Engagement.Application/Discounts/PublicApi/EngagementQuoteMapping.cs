using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.PublicApi;

internal static class EngagementQuoteMapping
{
    public static QuoteDiscountLine ToQuoteLine(EngagementCartPriceLine line) =>
        new(
            line.ItemId,
            line.ProductId,
            line.VendorId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.PiecesPerCarton,
            line.CategoryIds ?? [],
            line.VendorBranchId);

    public static EngagementCartQuote? MapQuote(DiscountQuoteResponse? quote) =>
        quote is null
            ? null
            : new EngagementCartQuote(
                quote.SubtotalMinorUnits,
                quote.DiscountMinorUnits,
                quote.TotalMinorUnits,
                [
                    .. quote.Applied.Select(applied => new EngagementAppliedCartDiscount(
                        applied.DiscountId,
                        applied.Name,
                        applied.Code,
                        applied.AmountMinorUnits,
                        applied.ReservedQuantity,
                        [
                            .. applied.Allocations.Select(allocation =>
                                new EngagementCartDiscountAllocation(
                                    allocation.ItemId,
                                    allocation.AmountMinorUnits))
                        ],
                        applied.AppliedTierPercent,
                        applied.AppliedTierFixedAmountMinorUnits))
                ])
            {
                VolumeRewards =
                [
                    .. quote.VolumeRewards.Select(reward => new EngagementVolumeReward(
                        reward.DiscountId,
                        reward.VendorId,
                        reward.TierId,
                        reward.Basis,
                        reward.RewardKind,
                        reward.Percent,
                        reward.FixedAmountMinorUnits,
                        reward.GiftOptions.Select(option => new EngagementVolumeGiftOption(
                            option.OptionId,
                            option.Items.Select(item => new EngagementVolumeGiftItem(item.ProductId, item.Quantity, item.Unit)).ToArray()))
                            .ToArray(), reward.Name, reward.TierMinimum))
                ]
            };
}
