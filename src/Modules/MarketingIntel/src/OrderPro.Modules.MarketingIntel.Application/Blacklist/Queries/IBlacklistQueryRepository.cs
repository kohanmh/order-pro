using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Blacklist.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

public interface IBlacklistQueryRepository : IQueryRepository
{
    Task<(int TotalCount, IReadOnlyList<ListBlacklistRow> Rows)> ListBlacklistAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);

    Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken);
}
