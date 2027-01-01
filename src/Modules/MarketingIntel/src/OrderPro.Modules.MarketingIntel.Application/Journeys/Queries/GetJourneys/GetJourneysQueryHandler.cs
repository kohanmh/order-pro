using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries;
using OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;

internal sealed class GetJourneysQueryHandler(IJourneysQueryRepository queries)
    : IQueryHandler<GetJourneysQuery, PaginatedResult<JourneyItemResponse>>
{
    public async Task<Result<PaginatedResult<JourneyItemResponse>>> Handle(
        GetJourneysQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedTriggers = search is null ? [] : JourneyTriggerLabels.TypesMatching(search);
        bool hasTriggerMatch = matchedTriggers.Length > 0;

        (int totalCount, IReadOnlyList<GetJourneysRow> rows) = await queries.GetJourneysAsync(search, page, pageSize, hasTriggerMatch, matchedTriggers, cancellationToken);

        List<JourneyItemResponse> items =
        [
            .. rows.Select(row => new JourneyItemResponse(
                row.Id,
                row.Name,
                JourneyTriggerLabels.ToPersian(row.TriggerType),
                row.IsActive))
        ];

        return new PaginatedResult<JourneyItemResponse>(items, page, pageSize, totalCount);
    }
}
