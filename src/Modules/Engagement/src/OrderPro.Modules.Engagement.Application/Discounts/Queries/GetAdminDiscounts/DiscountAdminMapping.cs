using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal static class DiscountAdminMapping
{
    public static GetAdminDiscountsResponse ToResponse(GetAdminDiscountsDataRow row)
    {
        PromotionValueKind valueKind = row.ReadValueKind();
        DiscountValuePresentation display = DiscountValuePresenter.Present(valueKind, row.Value, []);

        return new GetAdminDiscountsResponse(
            row.Id,
            row.Name,
            row.Code,
            ToPersian(row.Category),
            valueKind.ToString(),
            row.Value,
            display.Text,
            row.IsActive,
            row.IsExclusive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.StartsAtUtc,
            row.EndsAtUtc);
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

internal sealed class GetAdminDiscountsDataRow
{
    public string PlanStatus { get; init; } = "";
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public DiscountCategory Category { get; init; }
    public string ValueKind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public bool IsActive { get; init; }
    public bool IsExclusive { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }

    public PromotionValueKind ReadValueKind() =>
        Enum.TryParse((ValueKind ?? string.Empty).Trim(), true, out PromotionValueKind kind)
        && Enum.IsDefined(kind)
            ? kind
            : PromotionValueKind.Fixed;
}
