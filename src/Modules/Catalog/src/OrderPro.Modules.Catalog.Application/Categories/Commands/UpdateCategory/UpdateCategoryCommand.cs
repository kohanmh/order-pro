using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.UpdateCategory;

public sealed record UpdateCategoryCommand(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string? ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds,
    string RowVersion,
    string IdempotencyKey) : ICommand;
