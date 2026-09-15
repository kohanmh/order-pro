namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;

public sealed record CategoryAdminResponse(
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
