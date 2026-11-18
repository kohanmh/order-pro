namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

public sealed record GetAdminDiscountResponse(
    Guid Id,
    string Name,
    string Code,
    string Category,
    string ValueKind,
    decimal Value,
    decimal MinimumCartAmount,
    decimal MaximumDiscountAmount,
    int MinimumQuantity,
    bool IsExclusive,
    bool RequiresCode,
    int Priority,
    int UsageLimit,
    int MaximumDiscountedQuantity,
    string QuantityUnit,
    Guid? PaymentMethodId,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    bool IsActive,
    string RowVersion,
    string TargetingJson,
    IReadOnlyList<GetAdminDiscountProductResponse> Products,
    IReadOnlyList<GetAdminDiscountVendorResponse> Vendors,
    IReadOnlyList<GetAdminDiscountTierResponse> Tiers);

public sealed record GetAdminDiscountProductResponse(Guid Id, int Quantity);

public sealed record GetAdminDiscountVendorResponse(Guid Id);

public sealed record GetAdminDiscountTierResponse(int MinQuantity, int MaxQuantity, decimal MinAmount, decimal MaxAmount, decimal Value);

