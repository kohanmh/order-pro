using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

public sealed record ListAuditQuery(int Take) : IQuery<IReadOnlyList<ListedAudit>>;
