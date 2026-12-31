using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

internal sealed class GetVisitorVisitsQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    IVisitQueryRepository queries)
    : IQueryHandler<GetVisitorVisitsQuery, IReadOnlyList<RouteVisitResponse>>
{
    public async Task<Result<IReadOnlyList<RouteVisitResponse>>> Handle(
        GetVisitorVisitsQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<RouteVisitResponse>>(visitor.Error);
        }

        List<RouteVisitResponse> rows = await queries.GetVisitorVisitsAsync(request, visitor.Value.Id, cancellationToken);
        return rows;
    }
}
