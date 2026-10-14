using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

public sealed record GetVisitorProfilesQuery() : IQuery<IReadOnlyList<VisitorProfileResponse>>;
