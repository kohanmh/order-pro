using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Queries;

public interface IExperimentsQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedName>> ListExperimentsAsync(string? search, CancellationToken cancellationToken);
}
