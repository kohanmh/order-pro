using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Schedules;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using RouteScheduleEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.RouteSchedule;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Create;

internal sealed class CreateRouteScheduleCommandHandler(
    ISalesRouteCommandRepository routes,
    IVisitorProfileCommandRepository visitorProfiles,
    IRouteScheduleCommandRepository schedules,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateRouteScheduleCommand, RouteScheduleResponse>
{
    public async Task<Result<RouteScheduleResponse>> Handle(
        CreateRouteScheduleCommand request,
        CancellationToken cancellationToken)
    {
        if (!await routes.ExistsAsync(request.RouteId, cancellationToken))
        {
            return Result.Failure<RouteScheduleResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        if (!await visitorProfiles.ExistsAsync(request.VisitorId, cancellationToken))
        {
            return Result.Failure<RouteScheduleResponse>(VisitorErrors.NotFound(request.VisitorId));
        }

        Result<RouteScheduleEntity> create = RouteScheduleEntity.Create(
            request.RouteId,
            request.VisitorId,
            request.Weekday,
            request.CycleWeeks,
            request.CycleOffset,
            request.IsRecurring,
            request.StartDate,
            request.EndDate);
        if (create.IsFailure)
        {
            return Result.Failure<RouteScheduleResponse>(create.Error);
        }

        RouteScheduleEntity schedule = create.Value;
        Result configured = schedule.Configure(
            request.RouteId,
            request.VisitorId,
            request.Weekday,
            request.CycleWeeks,
            request.CycleOffset,
            request.IsRecurring,
            request.StartDate,
            request.EndDate,
            request.IsActive);
        if (configured.IsFailure)
        {
            return Result.Failure<RouteScheduleResponse>(configured.Error);
        }

        schedules.Add(schedule);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        if (save.IsFailure)
        {
            return Result.Failure<RouteScheduleResponse>(save.Error);
        }

        RouteScheduleEntity? savedSchedule = await schedules.GetByIdAsync(schedule.Id, cancellationToken);
        return savedSchedule is null
            ? Result.Failure<RouteScheduleResponse>(SalesRouteErrors.ScheduleNotFound(schedule.Id))
            : ScheduleMapper.Map(savedSchedule);
    }
}
