using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Start;

internal sealed class StartVisitCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    IRouteVisitCommandRepository visits,
    IVisitActivityCommandRepository activities,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<StartVisitCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        StartVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
        }

        RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        bool replay = visit.Status == "in_progress";
        if (!replay)
        {
            DateTime now = clock.UtcNow;
            Result started = visit.Start(now);
            if (started.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(started.Error);
            }

            Result<VisitActivity> activity = VisitActivity.Create(
                visit.Id,
                visitor.Value.UserId,
                VisitActivityActions.VisitStarted,
                "{}",
                now);
            if (activity.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(activity.Error);
            }

            activities.Add(activity.Value);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<FieldSalesResourceResponse>(save.Error)
            : new FieldSalesResourceResponse(visit.Id, replay);
    }
}
