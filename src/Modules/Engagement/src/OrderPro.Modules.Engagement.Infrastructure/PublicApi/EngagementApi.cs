using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Infrastructure.PublicApi;

internal sealed class EngagementApi(ISender sender, ILogger<EngagementApi> logger) : IEngagementApi
{
    public async Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default)
    {
        if (items is null || items.Count == 0)
        {
            return [];
        }

        // Catalog list prices are IRR Rial amounts. Engagement treats unitPriceMinorUnits
        // in that same scale — do not ×100 here.
        Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
            new PreviewProductPricesQuery(
                [
                    .. items.Select(item => new PreviewProductPriceItem(
                        item.ProductId,
                        (long)Math.Round(item.UnitPrice, MidpointRounding.AwayFromZero),
                        item.Quantity,
                        item.PiecesPerCarton,
                        item.CategoryIds ?? [],
                        item.VendorId))
                ],
                customerId,
                customerCategoryIds ?? [],
                storeCategoryIds ?? [],
                vendorId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "EngagementApi PreviewProductPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new EngagementPricePreviewResult(
                item.ProductId,
                item.HasDiscount,
                item.FinalPriceMinorUnits,
                item.DiscountPercent,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent))
        ];
    }
}
