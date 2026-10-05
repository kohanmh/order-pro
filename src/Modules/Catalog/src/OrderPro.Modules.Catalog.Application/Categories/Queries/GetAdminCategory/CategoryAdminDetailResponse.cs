using System.Text.Json.Serialization;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

public sealed record CategoryAdminNamedRef(Guid Id, string Name);

public sealed record CategoryAdminParentRef(
    Guid Id,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CategoryAdminNamedRef? Parent = null);

public sealed record CategoryAdminDetailResponse(
    Guid Id,
    string Name,
    string Slug,
    string ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    IReadOnlyList<CategoryAdminNamedRef> PaymentMethod,
    IReadOnlyList<CategoryAdminNamedRef> DeliveryMethod,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CategoryAdminParentRef? Parent = null);
