using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Schedules;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.ScheduleException.Commands.Create;

internal sealed class CreateScheduleExceptionCommandHandler(
    IScheduleExceptionRepository exceptions,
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

        Result<ScheduleException> create = ScheduleException.Create(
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

        exceptions.Insert(create.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ScheduleExceptionResponse>(save.Error)
            : ScheduleMapper.Map(create.Value);
    }
}
