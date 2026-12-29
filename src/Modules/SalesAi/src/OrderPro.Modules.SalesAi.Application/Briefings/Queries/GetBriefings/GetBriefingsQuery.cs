using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

public sealed record GetBriefingsQuery(
    int Page,
    int PageSize,
    Guid? VisitorUserId = null,
    DateOnly? Day = null,
    string SearchTerm = "") : IQuery<PaginatedResult<BriefingItemResponse>>;
