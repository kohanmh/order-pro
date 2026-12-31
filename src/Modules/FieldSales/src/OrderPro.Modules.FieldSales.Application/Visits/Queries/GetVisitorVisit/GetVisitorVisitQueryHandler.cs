using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;

internal sealed class GetVisitorVisitQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    IVisitQueryRepository queries)
    : IQueryHandler<GetVisitorVisitQuery, RouteVisitResponse>
{
    public async Task<Result<RouteVisitResponse>> Handle(
        GetVisitorVisitQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<RouteVisitResponse>(visitor.Error);
        }

        RouteVisitSqlRow? row = await queries.GetVisitorVisitAsync(request, visitor.Value.Id, cancellationToken);

        return row is null
            ? Result.Failure<RouteVisitResponse>(SalesRouteErrors.VisitNotFound(request.VisitId))
            : row.ToResponse();
    }
}
