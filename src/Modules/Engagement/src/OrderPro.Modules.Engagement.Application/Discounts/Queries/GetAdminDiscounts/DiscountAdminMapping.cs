using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal static class DiscountAdminMapping
{
    public static DiscountAdminResponse ToResponse(
        DiscountDataRow row,
        IReadOnlyList<DiscountTierDataRow> tiers,
        DiscountTargetSets targets,
        IReadOnlyDictionary<Guid, string> productNames,
        IReadOnlyDictionary<Guid, string> categoryNames,
        IReadOnlyDictionary<Guid, string> customerNames,
        IReadOnlyDictionary<Guid, string> customerCategoryNames,
        IReadOnlyDictionary<Guid, string> storeCategoryNames,
        IReadOnlyDictionary<Guid, string> vendorNames)
    {
        PromotionValueKind valueKind = row.ReadValueKind();
        DiscountQuantityUnit quantityUnit = row.ReadQuantityUnit();
        DiscountValuePresentation display = DiscountValuePresenter.Present(
            valueKind,
            row.Value,
            tiers.Select(x => x.Value).ToArray());

        return new DiscountAdminResponse(
            row.Id,
            row.Name,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.CreatedAtUtc,
            row.Code,
            ToPersian(row.Category),
            valueKind.ToString(),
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
            quantityUnit.ToString(),
            row.PaymentMethodId,
            row.StartsAtUtc,
            row.EndsAtUtc,
            [
                .. targets.ProductIds.Select(id =>
                    new DiscountProductAdminResponse(
                        id,
                        productNames.GetValueOrDefault(id) ?? string.Empty,
                        targets.ProductQuantities.GetValueOrDefault(id)))
            ],
            [
                .. targets.CategoryIds.Select(id =>
                    new DiscountCategoryAdminResponse(
                        id,
                        categoryNames.GetValueOrDefault(id) ?? string.Empty))
            ],
            [
                .. targets.CustomerIds.Select(id =>
                    new DiscountCustomerAdminResponse(
                        id,
                        customerNames.GetValueOrDefault(id) ?? string.Empty))
            ],
            [
                .. targets.CustomerCategoryIds.Select(id =>
                    new DiscountCustomerCategoryAdminResponse(
                        id,
                        customerCategoryNames.GetValueOrDefault(id) ?? string.Empty))
            ],
            [
                .. targets.StoreCategoryIds.Select(id =>
                    new DiscountStoreCategoryAdminResponse(
                        id,
                        storeCategoryNames.GetValueOrDefault(id) ?? string.Empty))
            ],
            [
                .. targets.VendorIds.Select(id =>
                    new DiscountVendorAdminResponse(id, vendorNames.GetValueOrDefault(id) ?? string.Empty))
            ],
            tiers.Select(x => new DiscountTierAdminResponse(
                x.MinQuantity,
                x.MaxQuantity,
                x.MinAmount,
                x.MaxAmount,
                x.Value)).ToArray(),
            row.OutsourceId,
            row.OutsourceProductDiscountGroupId);
    }

    private static string ToPersian(DiscountCategory category) => category switch
    {
        DiscountCategory.Product => "تخفیف کالا",
        DiscountCategory.Cart => "تخفیف سبد خرید",
        DiscountCategory.Payment => "تخفیف روش پرداخت",
        DiscountCategory.Combo => "تخفیف ترکیبی",
        DiscountCategory.Volume => "تخفیف حجمی",
        _ => category.ToString()
    };
}
