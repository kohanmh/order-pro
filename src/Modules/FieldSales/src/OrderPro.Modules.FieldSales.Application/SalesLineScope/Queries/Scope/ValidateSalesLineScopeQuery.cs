using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Scope;

public sealed record ValidateSalesLineScopeQuery(Guid SubjectId, IReadOnlyList<Guid> ProductIds)
    : IQuery<ValidateSalesLineScopeResponse>;
