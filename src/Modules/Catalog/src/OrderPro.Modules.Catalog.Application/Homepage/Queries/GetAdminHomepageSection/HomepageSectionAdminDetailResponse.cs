using System.Text.Json.Serialization;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

public sealed record HomepageSectionNamedRef(Guid Id, string Name);

public sealed record HomepageSectionAdminDetailResponse(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    HomepageSectionNamedRef? Category,
    IReadOnlyList<HomepageSectionNamedRef> Products,
    IReadOnlyList<HomepageSectionNamedRef> Customers,
    IReadOnlyList<HomepageSectionNamedRef> CustomerCategories,
    IReadOnlyList<HomepageSectionNamedRef> StoreCategories);
