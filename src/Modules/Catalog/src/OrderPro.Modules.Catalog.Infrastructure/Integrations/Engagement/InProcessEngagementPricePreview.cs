using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Catalog.Infrastructure.Integrations.Engagement;

internal sealed class InProcessEngagementPricePreview(IEngagementPricingApi engagementApi) : IProductPricePreview
{
    public async Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
        IReadOnlyList<CatalogPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return Array.Empty<CatalogPricePreviewResult>();
        }

        EngagementPricePreviewBatch preview = await engagementApi.TryPreviewProductPricesAsync(
            [
                .. items.Select(item => new EngagementPricePreviewItem(
                    item.ProductId,
                    item.UnitPrice,
                    item.Quantity,
                    item.PiecesPerCarton,
                    item.CategoryIds,
                    item.VendorId))
            ],
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            vendorId,
            cancellationToken);
        if (!preview.Succeeded)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Problem("Catalog.PricePreviewUnavailable", "Discount price preview is unavailable."));
        }

        return preview.Items
            .Select(item => new CatalogPricePreviewResult(
                item.ProductId,
                item.HasDiscount,
                item.FinalUnitPrice,
                item.DiscountPercent,
                item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent,
                item.HasTimedDiscount))
            .ToArray();
    }
}
