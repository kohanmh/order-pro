using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;

public sealed record GetAdminHomepageSectionProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? SectionId = null) : IQuery<PaginatedResult<HomepageSectionProductAdminResponse>>;

public sealed record HomepageSectionProductRef(Guid Id, string Name, string Sku);

public sealed record HomepageSectionProductAdminResponse(
    Guid Id,
    string Title,
    HomepageSectionProductRef Product);
