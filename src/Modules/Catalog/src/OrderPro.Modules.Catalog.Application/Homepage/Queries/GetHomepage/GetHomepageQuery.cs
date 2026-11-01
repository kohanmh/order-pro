using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

public sealed record GetHomepageQuery(
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<IReadOnlyList<HomepageSectionResponse>>;

public sealed record HomepageSectionResponse(
    Guid Id,
    string Title,
    string DisplayType,
    int SortOrder,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    IReadOnlyList<ProductCardResponse> Products);
