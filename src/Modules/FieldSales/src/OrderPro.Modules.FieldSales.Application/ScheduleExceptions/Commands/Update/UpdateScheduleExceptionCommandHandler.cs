using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Schedules;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using ScheduleExceptionEntity = OrderPro.Modules.FieldSales.Domain.SalesRoutes.ScheduleException;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Update;

internal sealed class UpdateScheduleExceptionCommandHandler(
    IScheduleExceptionCommandRepository exceptions,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateScheduleExceptionCommand, ScheduleExceptionResponse>
{
    public async Task<Result<ScheduleExceptionResponse>> Handle(
        UpdateScheduleExceptionCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Action, true, out ScheduleExceptionAction action))
        {
            return Result.Failure<ScheduleExceptionResponse>(SalesRouteErrors.InvalidAction);
        }

        ScheduleExceptionEntity? exception = await exceptions.GetByIdAsync(request.ExceptionId, cancellationToken);
        if (exception is null)
        {
            return Result.Failure<ScheduleExceptionResponse>(SalesRouteErrors.ExceptionNotFound(request.ExceptionId));
        }

        Result configured = exception.Configure(
            request.Date,
            request.RouteId,
            request.VisitorId,
            action,
            request.ReplacementVisitorId,
            request.Reason);
        if (configured.IsFailure)
        {
            return Result.Failure<ScheduleExceptionResponse>(configured.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<ScheduleExceptionResponse>(save.Error) : ScheduleMapper.Map(exception);
    }
}
