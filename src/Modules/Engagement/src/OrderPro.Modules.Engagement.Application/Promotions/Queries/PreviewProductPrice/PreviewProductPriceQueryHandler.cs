using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrice;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates =
            await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: new DiscountSchemeScope(
                    [request.ProductId],
                    request.CategoryIds ?? [],
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.VendorId is Guid vendorId ? [vendorId] : [],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);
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
