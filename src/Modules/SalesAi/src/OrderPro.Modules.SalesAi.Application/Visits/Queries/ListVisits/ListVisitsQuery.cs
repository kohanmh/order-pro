using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListVisitsQuery(
    int Page,
    int PageSize,
    Guid? VisitorUserId = null,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    string SearchTerm = "") : IQuery<PaginatedResult<ListedVisit>>;
