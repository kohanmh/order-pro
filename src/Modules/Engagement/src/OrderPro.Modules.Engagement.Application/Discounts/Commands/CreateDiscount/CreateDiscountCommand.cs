using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;

public sealed record CreateDiscountCommand(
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
    string IdempotencyKey,
    IReadOnlyList<Guid>? CategoryIds,
    IReadOnlyList<Guid>? ProductIds,
    IReadOnlyList<Guid>? CustomerIds,
    IReadOnlyList<Guid>? CustomerCategoryIds,
    IReadOnlyList<Guid>? StoreCategoryIds,
    IReadOnlyList<Guid>? VendorIds,
    IReadOnlyList<DiscountTierInput>? Tiers,
    IReadOnlyList<DiscountProductRequirementInput>? ProductRequirements = null,
    decimal? OutsourceId = null,
    decimal? OutsourceProductDiscountGroupId = null,
    ComboDiscountRules? ComboRules = null,
    string? ImagePath = null) : ICommand<Guid>;
