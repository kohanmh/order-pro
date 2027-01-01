using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScore;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScoreModels;
using OrderPro.Modules.MarketingIntel.Application.Scores.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries;

public interface IScoresQueryRepository : IQueryRepository
{
    Task<GetScoreRow?> GetScoreAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetScoresRow> Rows)> GetScoresAsync(string? search, int page, int pageSize, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListScoreModelsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ListedScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken);
}
