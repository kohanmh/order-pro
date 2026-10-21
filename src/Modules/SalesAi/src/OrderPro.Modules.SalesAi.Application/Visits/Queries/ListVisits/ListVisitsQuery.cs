using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListVisitsQuery(int Page, int PageSize) : IQuery<PaginatedResult<ListedVisit>>;
