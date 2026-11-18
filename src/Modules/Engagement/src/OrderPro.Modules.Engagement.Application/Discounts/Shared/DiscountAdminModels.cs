namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

public sealed record DiscountTierInput(
    int MinQuantity,
    int MaxQuantity,
    decimal MinAmount,
    decimal MaxAmount,
    decimal Value);

public sealed record DiscountProductRequirementInput(Guid ProductId, int Quantity);

public static class DiscountProductRequirementInputs
{
    public static IReadOnlyList<DiscountProductRequirementInput> Resolve(
        IReadOnlyList<Guid>? productIds,
        IReadOnlyList<DiscountProductRequirementInput>? requirements) =>
        requirements is { Count: > 0 }
            ? requirements
            : (productIds ?? [])
                .Select(id => new DiscountProductRequirementInput(id, 0))
                .ToArray();
}

public sealed record DiscountTierAdminResponse(
    int MinQuantity,
    int MaxQuantity,
    decimal MinAmount,
    decimal MaxAmount,
    decimal Value);

public sealed record DiscountProductAdminResponse(Guid Id, string Name, int Quantity);

public sealed record DiscountVendorAdminResponse(Guid Id, string Name);

public sealed record DiscountCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountCustomerAdminResponse(Guid Id, string Name);

public sealed record DiscountCustomerCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountStoreCategoryAdminResponse(Guid Id, string Name);

public sealed record DiscountAdminResponse(
    Guid Id,
    string Name,
    bool IsActive,
    string RowVersion,
    string Code,
    string ValueKind,
    decimal Value,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc
);
