namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

public sealed record HomepageSectionAdminResponse(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    string RowVersion);
