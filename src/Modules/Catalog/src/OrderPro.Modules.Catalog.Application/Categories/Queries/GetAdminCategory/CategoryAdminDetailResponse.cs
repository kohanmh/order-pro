namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

public sealed record CategoryAdminNamedRef(
    Guid Id,
    string Name,
    CategoryAdminNamedRef? Parent = null);

public sealed record CategoryAdminTaxRef(
    Guid Id,
    string Name,
    decimal Percent);

public sealed record CategoryAdminDetailResponse(
    Guid Id,
    string Name,
    string Slug,
    string ImagePath,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    CategoryAdminNamedRef? Parent,
    CategoryAdminTaxRef? Tax,
    IReadOnlyList<CategoryAdminNamedRef> PaymentMethods,
    IReadOnlyList<CategoryAdminNamedRef> DeliveryMethods);
