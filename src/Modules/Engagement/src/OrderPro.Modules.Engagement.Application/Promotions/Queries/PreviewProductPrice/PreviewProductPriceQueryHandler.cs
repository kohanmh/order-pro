using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrice;

internal sealed class PreviewProductPriceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICustomerStoreAccessApi customerApi, ICustomerDirectoryApi customerDirectory)
    : IQueryHandler<PreviewProductPriceQuery, ProductPricePreviewResponse>
{
    public async Task<Result<ProductPricePreviewResponse>> Handle(
        PreviewProductPriceQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> customerCategoryIds = request.CustomerCategoryIds ?? [];
        IReadOnlyList<Guid> storeCategoryIds = request.StoreCategoryIds ?? [];
        if (request.ResolveAudienceFromServer && request.CustomerId is Guid previewCustomer && previewCustomer != Guid.Empty)
        {
            Result<(IReadOnlyList<Guid> CustomerCategoryIds, IReadOnlyList<Guid> StoreCategoryIds)> resolvedAudience =
                await ServerDiscountAudience.ResolveAsync(
                    customerApi, customerDirectory,
                    request.UserId,
                    previewCustomer,
                    request.StoreId,
                    cancellationToken);
            if (resolvedAudience.IsFailure)
            {
                return Result.Failure<ProductPricePreviewResponse>(resolvedAudience.Error);
            }

            customerCategoryIds = resolvedAudience.Value.CustomerCategoryIds;
            storeCategoryIds = resolvedAudience.Value.StoreCategoryIds;
        }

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
                    customerCategoryIds,
                    storeCategoryIds,
                    request.VendorId is Guid vendorId ? [vendorId] : [],
                    FilterAudienceCategories: true),
                cancellationToken: cancellationToken);
        var audience = new DiscountAudience(
            request.CustomerId,
            customerCategoryIds.ToHashSet(),
            storeCategoryIds.ToHashSet(),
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
