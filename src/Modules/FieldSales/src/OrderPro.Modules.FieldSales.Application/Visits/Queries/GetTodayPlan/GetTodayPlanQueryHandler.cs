using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetTodayPlan;

internal sealed class GetTodayPlanQueryHandler(IDateTimeProvider clock, ISender sender)
    : IQueryHandler<GetTodayPlanQuery, DailyVisitSummaryResponse>
{
    public async Task<Result<DailyVisitSummaryResponse>> Handle(
        GetTodayPlanQuery request,
        CancellationToken cancellationToken)
    {
        DateOnly day = request.Day ?? DateOnly.FromDateTime(clock.UtcNow);
        Result<IReadOnlyList<RouteVisitResponse>> result =
            await sender.Send(new GetVisitorVisitsQuery(request.SubjectId, day), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<DailyVisitSummaryResponse>(result.Error);
        }

        IReadOnlyList<RouteVisitResponse> rows = result.Value;
        int done = rows.Count(x => x.Status == "done");
        return new DailyVisitSummaryResponse(
            rows.Count,
            done,
            rows.Count - done,
            rows.Count(x => x.Status == "done" && x.Outcome == "ordered"),
            rows.Count(x => x.Verification == "unverified"),
            rows);
    }
}
