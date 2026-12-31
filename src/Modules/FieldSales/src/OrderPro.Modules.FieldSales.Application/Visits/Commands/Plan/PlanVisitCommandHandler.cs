using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using RouteScheduleEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.RouteSchedule;
using ScheduleExceptionEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.ScheduleException;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Plan;

internal sealed class PlanVisitCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    ISalesRouteCommandRepository routes,
    IRouteStoreCommandRepository stores,
    IRouteScheduleCommandRepository schedules,
    IScheduleExceptionCommandRepository exceptions,
    IRouteVisitCommandRepository visits,
    IDateTimeProvider clock,
    IFieldSalesTransactionExecutor transaction) : ICommandHandler<PlanVisitCommand, FieldSalesResourceResponse>
{
    public Task<Result<FieldSalesResourceResponse>> Handle(
        PlanVisitCommand request,
        CancellationToken cancellationToken) =>
        transaction.ExecuteSerializableAsync(async ct =>
        {
            Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
                visitorProfiles,
                request.SubjectId,
                ct);
            if (visitor.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
            }

            RouteVisit? existing = await visits.GetByClientOperationAsync(request.ClientOperationId, ct);
            if (existing is not null)
            {
                return Same(existing, visitor.Value.Id, request)
                    ? new FieldSalesResourceResponse(existing.Id, true)
                    : Result.Failure<FieldSalesResourceResponse>(FieldSalesErrors.IdempotencyConflict);
            }

            SalesRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
            if (route is null || !route.IsActive)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.NotFound(request.RouteId));
            }

            Result scheduleGate = await ValidatePlanContextAsync(
                visitor.Value.Id,
                request,
                stores,
                schedules,
                exceptions,
                ct);
            if (scheduleGate.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(scheduleGate.Error);
            }

            Result<RouteVisit> planned = RouteVisit.Plan(
                request.RouteId,
                visitor.Value.Id,
                request.StoreId,
                request.CustomerId,
                request.VisitDate,
                request.Sequence,
                request.ClientOperationId,
                clock.UtcNow);
            if (planned.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(planned.Error);
            }

            visits.Add(planned.Value);
            return new FieldSalesResourceResponse(planned.Value.Id, false);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);

    private static async Task<Result> ValidatePlanContextAsync(
        Guid visitorId,
        PlanVisitCommand request,
        IRouteStoreCommandRepository stores,
        IRouteScheduleCommandRepository schedules,
        IScheduleExceptionCommandRepository exceptions,
        CancellationToken cancellationToken)
    {
        RouteStore? stop = await stores.GetActiveStopAsync(request.RouteId, request.StoreId, cancellationToken);
        if (stop is null)
        {
            return Result.Failure(SalesRouteErrors.StoreNotOnRoute);
        }

        if (stop.CustomerId != request.CustomerId)
        {
            return Result.Failure(SalesRouteErrors.CustomerMismatch);
        }

        var visitDay = DateOnly.FromDateTime(request.VisitDate);
        IReadOnlyList<RouteScheduleEntity> routeSchedules =
            await schedules.ListActiveForRouteAsync(request.RouteId, cancellationToken);
        RouteScheduleEntity[] due = routeSchedules.Where(x => x.OccursOn(visitDay)).ToArray();
        IReadOnlyList<ScheduleExceptionEntity> dayExceptions =
            await exceptions.ListForDayAsync(visitDay, cancellationToken);

        RouteScheduleEntity? linked = due.FirstOrDefault(x => x.VisitorId == visitorId);
        linked ??= due.FirstOrDefault(schedule =>
        {
            ScheduleExceptionEntity? matched = MostSpecific(dayExceptions, schedule);
            return matched?.Action == ScheduleExceptionAction.Reassign
                && matched.ReplacementVisitorId == visitorId;
        });

        if (linked is null)
        {
            return Result.Success();
        }

        ScheduleExceptionEntity? exception = MostSpecific(dayExceptions, linked);
        if (exception?.Action == ScheduleExceptionAction.Skip)
        {
            return Result.Failure(SalesRouteErrors.ScheduleExceptionSkip);
        }

        if (exception?.Action == ScheduleExceptionAction.Reassign)
        {
            Guid? replacement = exception.ReplacementVisitorId;
            if (visitorId != linked.VisitorId && visitorId != replacement)
            {
                return Result.Failure(SalesRouteErrors.VisitorNotScheduled);
            }
        }

        return Result.Success();
    }

    private static ScheduleExceptionEntity? MostSpecific(
        IEnumerable<ScheduleExceptionEntity> values,
        RouteScheduleEntity schedule) =>
        values
            .Where(x => (x.RouteId is null || x.RouteId == schedule.RouteId)
                && (x.VisitorId is null || x.VisitorId == schedule.VisitorId))
            .OrderByDescending(x => (x.RouteId.HasValue ? 1 : 0) + (x.VisitorId.HasValue ? 1 : 0))
            .FirstOrDefault();

    private static bool Same(RouteVisit visit, Guid visitorId, PlanVisitCommand request) =>
        visit.RouteId == request.RouteId
        && visit.VisitorId == visitorId
        && visit.StoreId == request.StoreId
        && visit.CustomerId == request.CustomerId
        && visit.VisitDate == request.VisitDate;
}
