using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Schedules.Commands;

internal sealed class DeleteScheduleCommandHandler(
    IRouteScheduleCommandRepository schedules,
    IScheduleExceptionCommandRepository exceptions,
    IRouteVisitCommandRepository visits,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteScheduleCommand>
{
    public async Task<Result> Handle(DeleteScheduleCommand request, CancellationToken cancellationToken)
    {
        if (request.Kind == DeleteScheduleKind.Schedule)
        {
            RouteSchedule? schedule = await schedules.GetByIdAsync(request.Id, cancellationToken);
            if (schedule is null)
            {
                return Result.Failure(SalesRouteErrors.ScheduleNotFound(request.Id));
            }
            schedules.Delete(schedule);
        }
        else if (request.Kind == DeleteScheduleKind.Exception)
        {
            ScheduleException? exception = await exceptions.GetByIdAsync(request.Id, cancellationToken);
            if (exception is null)
            {
                return Result.Failure(SalesRouteErrors.ExceptionNotFound(request.Id));
            }
            exceptions.Delete(exception);
        }
        else
        {
            RouteVisit? visit = await visits.GetByIdAsync(request.Id, cancellationToken);
            if (visit is null)
            {
                return Result.Failure(SalesRouteErrors.VisitNotFound(request.Id));
            }
            if (visit.Status == "in_progress")
            {
                return Result.Failure(SalesRouteErrors.VisitInProgressCannotDelete);
            }
            visits.Delete(visit);
        }
        return await unitOfWork.SaveAsync(FieldSalesErrors.ConcurrencyConflict, FieldSalesErrors.ConcurrencyConflict, cancellationToken);
    }
}
