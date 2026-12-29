using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;

public sealed record ListAdminContentDraftsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<AdminContentDraftItemResponse>>;
