using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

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
        // PiecesPerCarton = 0 means "packaging unknown": previews still price the line,
        // and carton-unit schemes simply never qualify that product.
        if (items.Count > 100
            || items.Any(item => item.ProductId == Guid.Empty
                || item.UnitPriceMinorUnits < 0
                || item.Quantity <= 0
                || item.PiecesPerCarton < 0))
        {
            return Result.Failure<IReadOnlyList<ProductPricePreviewItemResponse>>(DiscountErrors.InvalidPreview);
        }

        if (items.Count == 0)
        {
            return Array.Empty<ProductPricePreviewItemResponse>();
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        HashSet<string> couponCodes = CouponCodePolicy.Normalize(request.CouponCodes);
        IReadOnlyList<DiscountCandidate> loadedCandidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: couponCodes.Count == 0,
                cancellationToken: cancellationToken,
                scope: new DiscountSchemeScope(
                    ProductIds: [.. items.Select(item => item.ProductId)],
                    CategoryIds: [.. items.SelectMany(item => item.CategoryIds ?? [])],
                    CustomerId: request.CustomerId,
                    CustomerCategoryIds: request.CustomerCategoryIds ?? [],
                    StoreCategoryIds: request.StoreCategoryIds ?? [],
                    VendorIds: [.. items.Select(item => item.VendorId ?? request.VendorId ?? Guid.Empty)],
                    FilterAudienceCategories: true));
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
                value.MaxMarginPercent,
                item.CorrelationId));
        }

        return results;
    }
}
