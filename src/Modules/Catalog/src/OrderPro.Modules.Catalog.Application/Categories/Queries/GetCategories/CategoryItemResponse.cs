namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

public sealed record CategoryItemResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    IReadOnlyList<Guid> PaymentMethodIds,
    IReadOnlyList<Guid> DeliveryMethodIds);
