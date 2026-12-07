using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

public sealed record HomepageSectionResponse(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    int SortOrder,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    IReadOnlyList<ProductCardResponse> Products);
