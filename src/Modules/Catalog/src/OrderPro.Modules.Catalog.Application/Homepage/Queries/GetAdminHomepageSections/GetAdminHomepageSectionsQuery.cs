using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

public sealed record GetAdminHomepageSectionsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<HomepageSectionAdminResponse>>;
