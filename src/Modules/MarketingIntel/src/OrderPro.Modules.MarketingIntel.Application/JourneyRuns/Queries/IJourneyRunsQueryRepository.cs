using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries;

public interface IJourneyRunsQueryRepository : IQueryRepository
{
    Task<GetJourneyRunRow?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListJourneyRunsRow>> ListJourneyRunsAsync(string? search, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<SearchJourneyRunsRow>> SearchJourneyRunsAsync(string? search, DateTime? createdAtUtc, Guid? cursorId, int take, CancellationToken cancellationToken);
}
