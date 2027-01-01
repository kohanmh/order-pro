using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

public interface IAuditQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedAudit>> ListAuditAsync(string? search, int take, CancellationToken cancellationToken);
}
