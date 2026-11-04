using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

internal sealed class ListAuditQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListAuditQuery, IReadOnlyList<ListedAudit>>
{
    public async Task<Result<IReadOnlyList<ListedAudit>>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelAuditLog> rows = await store.ListAuditAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedAudit(item.Id, item.ActorId, item.Action, item.Subject, item.OccurredAtUtc)).ToArray();
    }
}
