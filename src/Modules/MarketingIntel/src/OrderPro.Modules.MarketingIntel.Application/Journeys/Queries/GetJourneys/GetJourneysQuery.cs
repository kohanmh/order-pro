using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;

public sealed record GetJourneysQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<JourneyItemResponse>>;
