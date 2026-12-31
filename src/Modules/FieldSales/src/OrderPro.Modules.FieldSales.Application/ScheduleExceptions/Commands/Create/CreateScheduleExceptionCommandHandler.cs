using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Schedules;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using ScheduleExceptionEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.ScheduleException;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Create;

internal sealed class CreateScheduleExceptionCommandHandler(
    IScheduleExceptionCommandRepository exceptions,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateScheduleExceptionCommand, ScheduleExceptionResponse>
{
    public async Task<Result<ScheduleExceptionResponse>> Handle(
        CreateScheduleExceptionCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Action, true, out ScheduleExceptionAction action))
        {
            return Result.Failure<ScheduleExceptionResponse>(SalesRouteErrors.InvalidAction);
        }

        Result<ScheduleExceptionEntity> create = ScheduleExceptionEntity.Create(
            request.Date,
            request.RouteId,
            request.VisitorId,
            action,
            request.ReplacementVisitorId,
            request.Reason,
            clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<ScheduleExceptionResponse>(create.Error);
        }

        exceptions.Add(create.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ScheduleExceptionResponse>(save.Error)
            : ScheduleMapper.Map(create.Value);
    }
}
