using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

public interface IGetBriefingQueryRepository : IQueryRepository
{
    Task<GetBriefingRow?> ReadAsync(GetBriefingQuery request, CancellationToken cancellationToken);
}
