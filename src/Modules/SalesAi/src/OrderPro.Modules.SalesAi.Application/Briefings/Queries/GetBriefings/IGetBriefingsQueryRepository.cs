using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

public interface IGetBriefingsQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetBriefingsRow> Rows)> ReadAsync(GetBriefingsQuery request, int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);
}
