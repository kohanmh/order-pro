using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

public sealed record ListedAudit(Guid Id, Guid? ActorId, string Action, string Subject, DateTime OccurredAtUtc);
public sealed record ListAuditQuery(int Take) : IQuery<IReadOnlyList<ListedAudit>>;

internal sealed class ListAuditQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListAuditQuery, IReadOnlyList<ListedAudit>>
{
    public async Task<Result<IReadOnlyList<ListedAudit>>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelAuditLog> rows = await store.ListAuditAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedAudit(item.Id, item.ActorId, item.Action, item.Subject, item.OccurredAtUtc)).ToArray();
    }
}
