using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;
using OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries;

public interface IJourneysQueryRepository : IQueryRepository
{
    Task<GetJourneyRow?> GetJourneyAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetJourneysRow> Rows)> GetJourneysAsync(string? search, int page, int pageSize, bool hasTriggerMatch, string[] matchedTriggers, CancellationToken cancellationToken);
}
