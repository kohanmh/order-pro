using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Schedules;

public sealed record RouteScheduleResponse(
    Guid Id,
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsActive,
    string RowVersion,
    Guid? RouteSalesLineId = null,
    Guid? VisitorSalesLineId = null,
    bool LinesMatch = true);

public sealed record ScheduleExceptionResponse(
    Guid Id,
    DateTime Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason,
    DateTime CreatedAtUtc);

internal static class ScheduleMapper
{
    internal static RouteScheduleResponse Map(RouteSchedule schedule) =>
        new(
            schedule.Id,
            schedule.RouteId,
            schedule.VisitorId,
            schedule.Weekday,
            schedule.CycleWeeks,
            schedule.CycleOffset,
            schedule.IsActive,
            Convert.ToBase64String(schedule.RowVersion ?? []));

    internal static RouteScheduleResponse Map(ScheduleRow row) =>
        new(
            row.Id,
            row.RouteId,
            row.VisitorId,
            row.Weekday,
            row.CycleWeeks,
            row.CycleOffset,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.RouteSalesLineId,
            row.VisitorSalesLineId,
            row.LinesMatch);

    internal static ScheduleExceptionResponse Map(ScheduleException exception) =>
        new(
            exception.Id,
            exception.Date.ToDateTime(TimeOnly.MinValue),
            exception.RouteId,
            exception.VisitorId,
            exception.Action.ToString(),
            exception.ReplacementVisitorId,
            exception.Reason,
            exception.CreatedAtUtc);

    internal sealed record ScheduleRow(
        Guid Id,
        Guid RouteId,
        Guid VisitorId,
        int Weekday,
        int CycleWeeks,
        int CycleOffset,
        bool IsActive,
        byte[] RowVersion,
        Guid? RouteSalesLineId,
        Guid? VisitorSalesLineId,
        bool LinesMatch);
}

public sealed record GetRouteSchedulesQuery() : IQuery<IReadOnlyList<RouteScheduleResponse>>;

internal sealed class GetRouteSchedulesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteSchedulesQuery, IReadOnlyList<RouteScheduleResponse>>
{
    public async Task<Result<IReadOnlyList<RouteScheduleResponse>>> Handle(
        GetRouteSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.Id, s.RouteId, s.VisitorId, s.Weekday, s.CycleWeeks, s.CycleOffset, s.IsActive, s.RowVersion,
                r.SalesLineId AS RouteSalesLineId,
                vp.SalesLineId AS VisitorSalesLineId,
                CAST(
                    CASE
                        WHEN (r.SalesLineId IS NULL AND vp.SalesLineId IS NULL)
                          OR (r.SalesLineId = vp.SalesLineId)
                        THEN 1 ELSE 0
                    END AS bit) AS LinesMatch
            FROM [fieldsales].RouteSchedules AS s
            INNER JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [fieldsales].VisitorProfiles AS vp ON vp.Id = s.VisitorId
            ORDER BY s.Weekday, s.RouteId, s.VisitorId;
            """;

        List<ScheduleMapper.ScheduleRow> rows =
            (await connection.QueryAsync<ScheduleMapper.ScheduleRow>(sql)).AsList();
        return rows.Select(row => ScheduleMapper.Map(row)).ToList();
    }
}

public sealed record CreateRouteScheduleCommand(
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsActive) : ICommand<RouteScheduleResponse>;

public sealed record UpdateRouteScheduleCommand(
    Guid ScheduleId,
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsActive,
    string RowVersion) : ICommand<RouteScheduleResponse>;

internal sealed class UpdateRouteScheduleCommandValidator : AbstractValidator<UpdateRouteScheduleCommand>
{
    public UpdateRouteScheduleCommandValidator()
    {
        RuleFor(x => x.ScheduleId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.VisitorId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class UpdateRouteScheduleCommandHandler(
    IRouteScheduleRepository schedules,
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

        RouteSchedule? schedule = await schedules.GetAsync(request.ScheduleId, cancellationToken);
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

        return save.IsFailure ? Result.Failure<RouteScheduleResponse>(save.Error) : ScheduleMapper.Map(schedule);
    }
}

public sealed record GetScheduleExceptionsQuery(DateOnly? Day) : IQuery<IReadOnlyList<ScheduleExceptionResponse>>;

internal sealed class GetScheduleExceptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetScheduleExceptionsQuery, IReadOnlyList<ScheduleExceptionResponse>>
{
    public async Task<Result<IReadOnlyList<ScheduleExceptionResponse>>> Handle(
        GetScheduleExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
        """
            SELECT TOP (250) e.Id, e.Date, e.RouteId, e.VisitorId, e.Action, e.ReplacementVisitorId,
                   e.Reason, e.CreatedAtUtc
            FROM [fieldsales].ScheduleExceptions AS e
            WHERE (@Day IS NULL OR e.Date = @Day)
            ORDER BY e.Date DESC, e.Id;
        """;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        List<ScheduleExceptionResponse> rows = (await connection.QueryAsync<ScheduleExceptionResponse>(sql, new { day })).AsList();

        return rows;
    }
}

public sealed record CreateScheduleExceptionCommand(
    DateOnly Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason) : ICommand<ScheduleExceptionResponse>;

internal sealed class CreateScheduleExceptionCommandValidator : AbstractValidator<CreateScheduleExceptionCommand>
{
    public CreateScheduleExceptionCommandValidator()
    {
        RuleFor(x => x.Action).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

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

public sealed record UpdateScheduleExceptionCommand(
    Guid ExceptionId,
    DateOnly Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason) : ICommand<ScheduleExceptionResponse>;

internal sealed class UpdateScheduleExceptionCommandValidator : AbstractValidator<UpdateScheduleExceptionCommand>
{
    public UpdateScheduleExceptionCommandValidator()
    {
        RuleFor(x => x.ExceptionId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

internal sealed class UpdateScheduleExceptionCommandHandler(
    IScheduleExceptionRepository exceptions,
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

        ScheduleException? exception = await exceptions.GetAsync(request.ExceptionId, cancellationToken);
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
