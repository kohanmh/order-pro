using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Schedules;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using RouteScheduleEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.RouteSchedule;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Update;

internal sealed class UpdateRouteScheduleCommandHandler(
    IRouteScheduleCommandRepository schedules,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateRouteScheduleCommand, RouteScheduleResponse>
{
    public async Task<Result<RouteScheduleResponse>> Handle(
        UpdateRouteScheduleCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<RouteScheduleResponse>(version.Error);
        }

        RouteScheduleEntity? schedule = await schedules.GetByIdAsync(request.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<RouteScheduleResponse>(SalesRouteErrors.ScheduleNotFound(request.ScheduleId));
        }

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

        schedules.SetOriginalRowVersion(schedule, version.Value);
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
