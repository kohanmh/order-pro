using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;

public sealed record GetVisitorAccessScopeQuery(Guid SubjectId) : IQuery<VisitorAccessScopeResponse>;

