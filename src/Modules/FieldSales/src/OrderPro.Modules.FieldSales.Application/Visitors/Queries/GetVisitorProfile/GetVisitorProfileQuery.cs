using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

public sealed record GetVisitorProfileQuery(Guid SubjectId) : IQuery<VisitorMeResponse>;
