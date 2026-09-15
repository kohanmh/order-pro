using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;

public sealed record CreateCategoryCommand(
    string Name,
    string Slug,
    Guid? ParentId,
    string? ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds,
    string IdempotencyKey) : ICommand<Guid>;
