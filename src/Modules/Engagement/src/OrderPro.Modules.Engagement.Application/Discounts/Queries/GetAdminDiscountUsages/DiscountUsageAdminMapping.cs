namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

internal static class DiscountUsageAdminMapping
{
    public static DiscountUsageAdminResponse Map(
        DiscountUsageRow row,
        IReadOnlyDictionary<Guid, string> customerNames)
    {
        customerNames.TryGetValue(row.CustomerId, out string? customerName);

        return new DiscountUsageAdminResponse(
            row.Id,
            row.OrderId,
            row.Amount,
            row.CreatedAtUtc,
            row.DiscountId is Guid discountId
                ? new DiscountUsageDiscountRef(
                    discountId,
                    row.DiscountName ?? string.Empty,
                    row.DiscountCode ?? string.Empty)
                : null,
            new DiscountUsageCustomerRef(row.CustomerId, customerName ?? string.Empty),
            row.PromotionId is Guid promotionId
                ? new DiscountUsagePromotionRef(promotionId, row.PromotionCode ?? string.Empty)
                : null);
    }
}

internal sealed record DiscountUsageRow(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    DateTime CreatedAtUtc,
    Guid CustomerId,
    Guid? DiscountId,
    string? DiscountName,
    string? DiscountCode,
    Guid? PromotionId,
    string? PromotionCode);
