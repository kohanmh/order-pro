using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

public interface ISearchBriefingsQueryRepository : IQueryRepository
{
    Task<List<SearchBriefingsRow>> ReadAsync(string? search, BriefingSearchCursor? cursor, int limit, CancellationToken cancellationToken);
}
