using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

public sealed record GetAdminSessionsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<SessionAdminItemResponse>>;
