using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

public sealed record GetVisitorProfileQuery(Guid SubjectId, string AccessToken = "")
    : IQuery<VisitorMeResponse>;
