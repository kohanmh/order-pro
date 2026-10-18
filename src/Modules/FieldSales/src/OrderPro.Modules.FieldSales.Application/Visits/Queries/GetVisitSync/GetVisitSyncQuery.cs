using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;

public sealed record GetVisitSyncQuery(Guid SubjectId, string? Cursor, int? Limit) : IQuery<VisitSyncPageResponse>;
