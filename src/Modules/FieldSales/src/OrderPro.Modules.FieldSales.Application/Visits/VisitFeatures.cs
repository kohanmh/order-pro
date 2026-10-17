using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using FluentValidation;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Planning;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visits;

public sealed record RouteVisitResponse(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    DateOnly VisitDate,
    int Sequence,
    string Status,
    string Outcome,
    string OutcomeNote,
    Guid? AssistedOrderId,
    string? AssistedOrderStatus,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime UpdatedAtUtc,
    string Verification,
    string VerificationStrength,
    int? CheckInDistanceMeters,
    bool NfcReady = false,
    bool QrReady = false,
    bool GpsReady = false);

public sealed record VisitSyncPageResponse(
    IReadOnlyList<RouteVisitResponse> Items,
    string? NextCursor,
    bool HasMore);

internal sealed class RouteVisitSqlRow
{
    public Guid Id { get; set; }
    public Guid RouteId { get; set; }
    public Guid StoreId { get; set; }
    public Guid CustomerId { get; set; }
    public DateTime VisitDate { get; set; }
    public int Sequence { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public string OutcomeNote { get; set; } = string.Empty;
    public Guid? AssistedOrderId { get; set; }
    public string? AssistedOrderStatus { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string Verification { get; set; } = string.Empty;
    public string VerificationStrength { get; set; } = string.Empty;
    public int? CheckInDistanceMeters { get; set; }
    public bool NfcReady { get; set; }
    public bool QrReady { get; set; }
    public bool GpsReady { get; set; }

    public RouteVisitResponse ToResponse() =>
        new(
            Id,
            RouteId,
            StoreId,
            CustomerId,
            DateOnly.FromDateTime(VisitDate),
            Sequence,
            Status,
            Outcome,
            OutcomeNote,
            AssistedOrderId,
            AssistedOrderStatus,
            StartedAtUtc,
            CompletedAtUtc,
            UpdatedAtUtc,
            Verification,
            VerificationStrength,
            CheckInDistanceMeters,
            NfcReady,
            QrReady,
            GpsReady);
}

public sealed record DailyVisitSummaryResponse(
    int Total,
    int Done,
    int Remaining,
    int Ordered,
    int Unverified,
    IReadOnlyList<RouteVisitResponse> Visits);

public sealed record VisitCheckInResponse(
    Guid VisitId,
    bool IsReplay,
    bool Verified,
    string Verification,
    string Strength,
    int? DistanceMeters,
    string VerificationDetail,
    IReadOnlyList<string> Passed,
    IReadOnlyList<string> Failed,
    IReadOnlyList<string> Unavailable,
    IReadOnlyList<string> Reasons);

public sealed record AdminRouteVisitResponse(
    Guid Id,
    Guid RouteId,
    Guid VisitorId,
    Guid StoreId,
    Guid CustomerId,
    DateTime VisitDate,
    int Sequence,
    string Status,
    string Outcome,
    string OutcomeNote,
    Guid? AssistedOrderId,
    string ClientOperationId,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    string Verification,
    string VerificationStrength,
    decimal? CheckInLatitude,
    decimal? CheckInLongitude,
    int? CheckInDistanceMeters,
    string VerificationDetail,
    string ScannedNfcTagUid,
    string ScannedQrCode,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

internal static class VisitReadModel
{
    internal static AdminRouteVisitResponse MapAdmin(RouteVisit visit) =>
        new(
            visit.Id,
            visit.RouteId,
            visit.VisitorId,
            visit.StoreId,
            visit.CustomerId,
            visit.VisitDate,
            visit.Sequence,
            visit.Status,
            visit.Outcome,
            visit.OutcomeNote,
            visit.AssistedOrderId,
            visit.ClientOperationId,
            visit.StartedAtUtc,
            visit.CompletedAtUtc,
            visit.Verification,
            visit.VerificationStrength,
            visit.CheckInLatitude,
            visit.CheckInLongitude,
            visit.CheckInDistanceMeters,
            visit.VerificationDetail,
            visit.ScannedNfcTagUid,
            visit.ScannedQrCode,
            visit.CreatedAtUtc,
            visit.UpdatedAtUtc);
}

public sealed record GetVisitorVisitsQuery(Guid SubjectId, DateOnly? Day)
    : IQuery<IReadOnlyList<RouteVisitResponse>>;

internal sealed class GetVisitorVisitsQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorVisitsQuery, IReadOnlyList<RouteVisitResponse>>
{
    public async Task<Result<IReadOnlyList<RouteVisitResponse>>> Handle(
        GetVisitorVisitsQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<RouteVisitResponse>>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.Id, v.RouteId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status, v.Outcome, v.OutcomeNote,
                v.AssistedOrderId,
                (SELECT TOP (1) o.Status FROM [fieldsales].AssistedOrders AS o WHERE o.VisitId = v.Id) AS AssistedOrderStatus,
                v.StartedAtUtc, v.CompletedAtUtc, v.UpdatedAtUtc, v.Verification, v.VerificationStrength,
                v.CheckInDistanceMeters,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.NfcTagUid)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS NfcReady,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.QrCode)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS QrReady,
                CAST(CASE WHEN rs.Latitude IS NOT NULL AND rs.Longitude IS NOT NULL THEN 1 ELSE 0 END AS bit) AS GpsReady
            FROM [fieldsales].RouteVisits AS v
            LEFT JOIN [fieldsales].RouteStores AS rs
                ON rs.RouteId = v.RouteId AND rs.StoreId = v.StoreId
            WHERE v.VisitorId = @VisitorId AND (@Day IS NULL OR v.VisitDate = @Day)
            ORDER BY v.VisitDate, v.Sequence, v.Id;
            """;

        List<RouteVisitResponse> rows = (await connection.QueryAsync<RouteVisitSqlRow>(
            sql,
            new
            {
                VisitorId = visitor.Value.Id,
                Day = request.Day?.ToDateTime(TimeOnly.MinValue)
            })).AsList()
            .ConvertAll(row => row.ToResponse());
        return rows;
    }
}

public sealed record GetVisitorVisitQuery(Guid SubjectId, Guid VisitId) : IQuery<RouteVisitResponse>;

internal sealed class GetVisitorVisitQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorVisitQuery, RouteVisitResponse>
{
    public async Task<Result<RouteVisitResponse>> Handle(
        GetVisitorVisitQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<RouteVisitResponse>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.Id, v.RouteId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status, v.Outcome, v.OutcomeNote,
                v.AssistedOrderId,
                (SELECT TOP (1) o.Status FROM [fieldsales].AssistedOrders AS o WHERE o.VisitId = v.Id) AS AssistedOrderStatus,
                v.StartedAtUtc, v.CompletedAtUtc, v.UpdatedAtUtc, v.Verification, v.VerificationStrength,
                v.CheckInDistanceMeters,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.NfcTagUid)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS NfcReady,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.QrCode)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS QrReady,
                CAST(CASE WHEN rs.Latitude IS NOT NULL AND rs.Longitude IS NOT NULL THEN 1 ELSE 0 END AS bit) AS GpsReady
            FROM [fieldsales].RouteVisits AS v
            LEFT JOIN [fieldsales].RouteStores AS rs
                ON rs.RouteId = v.RouteId AND rs.StoreId = v.StoreId
            WHERE v.VisitorId = @VisitorId AND v.Id = @VisitId;
            """;

        RouteVisitSqlRow? row = await connection.QuerySingleOrDefaultAsync<RouteVisitSqlRow>(
            sql,
            new { VisitorId = visitor.Value.Id, request.VisitId });

        return row is null
            ? Result.Failure<RouteVisitResponse>(SalesRouteErrors.VisitNotFound(request.VisitId))
            : row.ToResponse();
    }
}

public sealed record GetVisitSyncQuery(Guid SubjectId, string? Cursor, int? Limit) : IQuery<VisitSyncPageResponse>;

internal sealed class GetVisitSyncQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitSyncQuery, VisitSyncPageResponse>
{
    public async Task<Result<VisitSyncPageResponse>> Handle(
        GetVisitSyncQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);

        if (visitor.IsFailure)
        {
            return Result.Failure<VisitSyncPageResponse>(visitor.Error);
        }

        Result<(DateTime? After, Guid AfterId)> cursor = Decode(request.Cursor);
        if (cursor.IsFailure)
        {
            return Result.Failure<VisitSyncPageResponse>(cursor.Error);
        }

        int limit = FieldSalesLimit.Clamp(request.Limit, 100, 200);
        int take = limit + 1;
        Guid visitorId = visitor.Value.Id;
        DateTime? afterUtc = cursor.Value.After;
        Guid afterId = cursor.Value.AfterId;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                v.Id, v.RouteId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status, v.Outcome, v.OutcomeNote,
                v.AssistedOrderId,
                (SELECT TOP (1) o.Status FROM [fieldsales].AssistedOrders AS o WHERE o.VisitId = v.Id) AS AssistedOrderStatus,
                v.StartedAtUtc, v.CompletedAtUtc, v.UpdatedAtUtc, v.Verification, v.VerificationStrength,
                v.CheckInDistanceMeters,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.NfcTagUid)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS NfcReady,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.QrCode)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS QrReady,
                CAST(CASE WHEN rs.Latitude IS NOT NULL AND rs.Longitude IS NOT NULL THEN 1 ELSE 0 END AS bit) AS GpsReady
            FROM [fieldsales].RouteVisits AS v
            LEFT JOIN [fieldsales].RouteStores AS rs
                ON rs.RouteId = v.RouteId AND rs.StoreId = v.StoreId
            WHERE v.VisitorId = @VisitorId
              AND (
                    @AfterUtc IS NULL
                    OR v.UpdatedAtUtc > @AfterUtc
                    OR (v.UpdatedAtUtc = @AfterUtc AND v.Id > @AfterId)
                  )
            ORDER BY v.UpdatedAtUtc, v.Id
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        List<RouteVisitResponse> rows = (await connection.QueryAsync<RouteVisitSqlRow>(
            sql,
            new
            {
                VisitorId = visitorId,
                AfterUtc = afterUtc,
                AfterId = afterId,
                Take = take
            })).AsList()
            .ConvertAll(row => row.ToResponse());

        bool hasMore = rows.Count > limit;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        RouteVisitResponse? last = rows.Count == 0 ? null : rows[^1];
        return new VisitSyncPageResponse(
            rows,
            last is null ? request.Cursor : Encode(last.UpdatedAtUtc, last.Id),
            hasMore);
    }

    private static string Encode(DateTime time, Guid id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{time.Ticks}:{id:D}"));

    private static Result<(DateTime? After, Guid AfterId)> Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, Guid.Empty);
        }

        try
        {
            string[] parts = Encoding.UTF8.GetString(Convert.FromBase64String(value)).Split(':');
            var after = new DateTime(long.Parse(parts[0], CultureInfo.InvariantCulture), DateTimeKind.Utc);
            return after.Year < 1753
                ? (null, Guid.Empty)
                : (after, Guid.Parse(parts[1]));
        }
        catch (Exception exception) when (exception is FormatException or IndexOutOfRangeException
            or ArgumentException or OverflowException)
        {
            return Result.Failure<(DateTime? After, Guid AfterId)>(FieldSalesErrors.InvalidCursor);
        }
    }
}

public sealed record GetTodayPlanQuery(Guid SubjectId, DateOnly? Day) : IQuery<DailyVisitSummaryResponse>;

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

public sealed record GetAdminVisitsQuery(
    DateOnly? Day,
    string? Status,
    Guid? VisitorId,
    Guid? RouteId,
    int Page,
    int PageSize) : IQuery<PaginatedResult<AdminRouteVisitResponse>>;

internal sealed class GetAdminVisitsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVisitsQuery, PaginatedResult<AdminRouteVisitResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteVisitResponse>>> Handle(
        GetAdminVisitsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 1,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string filters =
            """
            FROM [fieldsales].RouteVisits AS v
            WHERE (@Day IS NULL OR v.VisitDate = @Day)
              AND (@VisitorId IS NULL OR v.VisitorId = @VisitorId)
              AND (@RouteId IS NULL OR v.RouteId = @RouteId)
              AND (@Status IS NULL OR v.Status = @Status)
            """;

        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        var parameters = new
        {
            Day = day,
            request.VisitorId,
            request.RouteId,
            Status = status,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {filters};", parameters);
        string dataSql =
            $"""
            SELECT
                v.Id, v.RouteId, v.VisitorId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status,
                v.Outcome, v.OutcomeNote, v.AssistedOrderId, v.ClientOperationId, v.StartedAtUtc, v.CompletedAtUtc,
                v.Verification, v.VerificationStrength, v.CheckInLatitude, v.CheckInLongitude,
                v.CheckInDistanceMeters, v.VerificationDetail, v.ScannedNfcTagUid, v.ScannedQrCode,
                v.CreatedAtUtc, v.UpdatedAtUtc
            {filters}
            ORDER BY v.VisitDate DESC, v.Sequence, v.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<AdminRouteVisitResponse> rows =
            (await connection.QueryAsync<AdminRouteVisitResponse>(dataSql, parameters)).AsList();
        return new PaginatedResult<AdminRouteVisitResponse>(rows, page, pageSize, totalCount);
    }
}

public sealed record PlanVisitCommand(
    Guid SubjectId,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    DateTime VisitDate,
    int Sequence,
    string ClientOperationId) : ICommand<FieldSalesResourceResponse>;

internal sealed class PlanVisitCommandValidator : AbstractValidator<PlanVisitCommand>
{
    public PlanVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.ClientOperationId).NotEmpty().MaximumLength(160);
    }
}

internal sealed class PlanVisitCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesRouteRepository routes,
    IRouteStoreRepository stores,
    IRouteScheduleRepository schedules,
    IScheduleExceptionRepository exceptions,
    IRouteVisitRepository visits,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<PlanVisitCommand, FieldSalesResourceResponse>
{
    public Task<Result<FieldSalesResourceResponse>> Handle(
        PlanVisitCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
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

            SalesRoute? route = await routes.GetAsync(request.RouteId, ct);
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

            visits.Insert(planned.Value);
            return new FieldSalesResourceResponse(planned.Value.Id, false);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);

    private static async Task<Result> ValidatePlanContextAsync(
        Guid visitorId,
        PlanVisitCommand request,
        IRouteStoreRepository stores,
        IRouteScheduleRepository schedules,
        IScheduleExceptionRepository exceptions,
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
        IReadOnlyList<RouteSchedule> routeSchedules =
            await schedules.ListActiveForRouteAsync(request.RouteId, cancellationToken);
        RouteSchedule[] due = routeSchedules.Where(x => x.OccursOn(visitDay)).ToArray();
        IReadOnlyList<ScheduleException> dayExceptions =
            await exceptions.ListForDayAsync(visitDay, cancellationToken);

        RouteSchedule? linked = due.FirstOrDefault(x => x.VisitorId == visitorId);
        linked ??= due.FirstOrDefault(schedule =>
        {
            ScheduleException? matched = MostSpecific(dayExceptions, schedule);
            return matched?.Action == ScheduleExceptionAction.Reassign
                && matched.ReplacementVisitorId == visitorId;
        });

        if (linked is null)
        {
            // Manual plan: no OccursOn schedule for this visitor — stop already validated.
            return Result.Success();
        }

        ScheduleException? exception = MostSpecific(dayExceptions, linked);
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

    private static ScheduleException? MostSpecific(
        IEnumerable<ScheduleException> values,
        RouteSchedule schedule) =>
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

public sealed record StartVisitCommand(Guid SubjectId, Guid VisitId) : ICommand<FieldSalesResourceResponse>;

internal sealed class StartVisitCommandValidator : AbstractValidator<StartVisitCommand>
{
    public StartVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
    }
}

internal sealed class StartVisitCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    IRouteVisitRepository visits,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<StartVisitCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        StartVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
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
            Result started = visit.Start(clock.UtcNow);
            if (started.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(started.Error);
            }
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

public sealed record CheckInVisitCommand(
    Guid SubjectId,
    Guid VisitId,
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    bool? NfcSignatureValid,
    string? QrCode) : ICommand<VisitCheckInResponse>;

internal sealed class CheckInVisitCommandValidator : AbstractValidator<CheckInVisitCommand>
{
    public CheckInVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
    }
}

internal sealed class CheckInVisitCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    IRouteVisitRepository visits,
    IRouteStoreRepository stores,
    ISalesRouteRepository routes,
    IVisitVerificationPolicyRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CheckInVisitCommand, VisitCheckInResponse>
{
    public async Task<Result<VisitCheckInResponse>> Handle(
        CheckInVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(visitor.Error);
        }

        RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<VisitCheckInResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        RouteStore? stop = await stores.GetActiveStopAsync(visit.RouteId, visit.StoreId, cancellationToken);
        if (stop is null)
        {
            return Result.Failure<VisitCheckInResponse>(SalesRouteErrors.TrustedStoreMissing);
        }

        SalesRoute? route = await routes.GetAsync(visit.RouteId, cancellationToken);
        VisitVerificationPolicy? routePolicy = route?.VerificationPolicyId is Guid policyId
            ? await policies.GetAsync(policyId, cancellationToken)
            : null;
        VisitVerificationPolicy? defaultPolicy = await policies.GetDefaultAsync(cancellationToken);
        Result<VisitVerificationPolicy> resolved =
            VerificationPolicyResolution.Resolve(routePolicy, defaultPolicy, clock.UtcNow);
        if (resolved.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(resolved.Error);
        }

        var evidence = new VisitEvidence(
            CleanLat(request.Latitude),
            CleanLng(request.Longitude),
            request.NfcTagUid,
            request.NfcSignatureValid,
            request.QrCode);
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(resolved.Value, stop, evidence);
        Result checkedIn = visit.CheckIn(
            result,
            evidence.Latitude,
            evidence.Longitude,
            clock.UtcNow,
            evidence.NfcTagUid,
            evidence.QrCode);
        if (checkedIn.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(checkedIn.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitCheckInResponse>(save.Error)
            : MapCheckIn(visit.Id, result);
    }

    private static VisitCheckInResponse MapCheckIn(Guid visitId, VisitVerificationResult result)
    {
        IReadOnlyList<string> passed = result.Passed;
        IReadOnlyList<string> failed = result.Failed;
        IReadOnlyList<string> unavailable = result.Unavailable;
        IReadOnlyList<string> reasons = result.Reasons;
        if (passed.Count == 0 && failed.Count == 0 && unavailable.Count == 0 && reasons.Count == 0)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(result.DetailJson);
                passed = ReadStringArray(doc.RootElement, "passed");
                failed = ReadStringArray(doc.RootElement, "failed");
                unavailable = ReadStringArray(doc.RootElement, "unavailable");
                reasons = ReadStringArray(doc.RootElement, "reasons");
            }
            catch (System.Text.Json.JsonException)
            {
                // Detail parse is best-effort for clients; verification already persisted.
            }
        }

        return new VisitCheckInResponse(
            visitId,
            false,
            result.Verified,
            result.Status,
            result.Strength,
            result.DistanceMeters,
            result.DetailJson,
            passed,
            failed,
            unavailable,
            reasons);
    }

    private static string[] ReadStringArray(System.Text.Json.JsonElement root, string name) =>
        root.TryGetProperty(name, out System.Text.Json.JsonElement node) && node.ValueKind == System.Text.Json.JsonValueKind.Array
            ? node.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => x.Length > 0).ToArray()
            : [];

    private static decimal? CleanLat(decimal? value) => value is >= -90 and <= 90 ? value : null;

    private static decimal? CleanLng(decimal? value) => value is >= -180 and <= 180 ? value : null;
}

public sealed record CompleteVisitCommand(
    Guid SubjectId,
    Guid VisitId,
    string Outcome,
    string? Note,
    Guid? AssistedOrderId) : ICommand<FieldSalesResourceResponse>;

internal sealed class CompleteVisitCommandValidator : AbstractValidator<CompleteVisitCommand>
{
    public CompleteVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

internal sealed class CompleteVisitCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    IRouteVisitRepository visits,
    IAssistedOrderRepository orders,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CompleteVisitCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        CompleteVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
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

        if (visit.Status == "done")
        {
            return visit.Outcome == request.Outcome
                && visit.OutcomeNote == (request.Note ?? string.Empty).Trim()
                && visit.AssistedOrderId == request.AssistedOrderId
                    ? new FieldSalesResourceResponse(visit.Id, true)
                    : Result.Failure<FieldSalesResourceResponse>(FieldSalesErrors.IdempotencyConflict);
        }

        if (string.Equals(request.Outcome, "ordered", StringComparison.Ordinal))
        {
            if (request.AssistedOrderId is null || request.AssistedOrderId == Guid.Empty)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.OrderRequired);
            }

            AssistedOrder? assisted = await orders.GetAsync(request.AssistedOrderId.Value, cancellationToken);
            if (assisted is not null
                && (assisted.VisitId != visit.Id
                    || assisted.CustomerId != visit.CustomerId
                    || assisted.StoreId != visit.StoreId
                    || assisted.VisitorId != visit.VisitorId))
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.OrderMismatch);
            }
        }

        Result completed = visit.Complete(request.Outcome, request.Note, request.AssistedOrderId, clock.UtcNow);
        if (completed.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(completed.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<FieldSalesResourceResponse>(save.Error)
            : new FieldSalesResourceResponse(visit.Id, false);
    }
}

public sealed record OverrideVisitCommand(Guid VisitId, Guid ActorId, string Reason, bool HasManagePermission)
    : ICommand<AdminRouteVisitResponse>;

internal sealed class OverrideVisitCommandValidator : AbstractValidator<OverrideVisitCommand>
{
    public OverrideVisitCommandValidator()
    {
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

internal sealed class OverrideVisitCommandHandler(
    IRouteVisitRepository visits,
    ISalesRouteRepository routes,
    IVisitorProfileRepository visitorProfiles,
    IVisitVerificationPolicyRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OverrideVisitCommand, AdminRouteVisitResponse>
{
    public async Task<Result<AdminRouteVisitResponse>> Handle(
        OverrideVisitCommand request,
        CancellationToken cancellationToken)
    {
        RouteVisit? visit = await visits.GetAsync(request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<AdminRouteVisitResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        SalesRoute? route = await routes.GetAsync(visit.RouteId, cancellationToken);
        VisitVerificationPolicy? routePolicy = route?.VerificationPolicyId is Guid policyId
            ? await policies.GetAsync(policyId, cancellationToken)
            : null;
        VisitVerificationPolicy? defaultPolicy = await policies.GetDefaultAsync(cancellationToken);
        Result<VisitVerificationPolicy> resolved =
            VerificationPolicyResolution.Resolve(routePolicy, defaultPolicy, clock.UtcNow);
        if (resolved.IsFailure)
        {
            return Result.Failure<AdminRouteVisitResponse>(resolved.Error);
        }

        VisitVerificationPolicy policy = resolved.Value;
        if (!policy.AllowSupervisorOverride)
        {
            return Result.Failure<AdminRouteVisitResponse>(VerificationErrors.OverrideNotAllowed);
        }

        if (!request.HasManagePermission)
        {
            Result actorAllowed = await IsSupervisorOfVisitorAsync(
                visitorProfiles,
                visit.VisitorId,
                request.ActorId,
                cancellationToken);
            if (actorAllowed.IsFailure)
            {
                return Result.Failure<AdminRouteVisitResponse>(actorAllowed.Error);
            }
        }

        Result overridden = visit.OverrideVerification(
            request.ActorId,
            request.Reason,
            clock.UtcNow,
            policy.Id);
        if (overridden.IsFailure)
        {
            return Result.Failure<AdminRouteVisitResponse>(overridden.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<AdminRouteVisitResponse>(save.Error)
            : VisitReadModel.MapAdmin(visit);
    }

    private static async Task<Result> IsSupervisorOfVisitorAsync(
        IVisitorProfileRepository visitorProfiles,
        Guid visitorId,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        VisitorProfile? visitor = await visitorProfiles.GetAsync(visitorId, cancellationToken);
        if (visitor?.SupervisorId is not Guid supervisorId)
        {
            return Result.Failure(VerificationErrors.OverrideForbidden);
        }

        if (supervisorId == actorId)
        {
            return Result.Success();
        }

        VisitorProfile? supervisor = await visitorProfiles.GetAsync(supervisorId, cancellationToken);
        return supervisor is not null && supervisor.UserId == actorId
            ? Result.Success()
            : Result.Failure(VerificationErrors.OverrideForbidden);
    }
}

public sealed record GenerateDailyVisitsDayResult(DateOnly Day, int Planned, int Created, int Existing);

public sealed record GenerateDailyVisitsResponse(
    IReadOnlyList<GenerateDailyVisitsDayResult> Days,
    int Planned,
    int Created,
    int Existing);

public sealed record GenerateDailyVisitsCommand(DateOnly? Day, int? DaysAhead)
    : ICommand<GenerateDailyVisitsResponse>;

internal sealed class GenerateDailyVisitsCommandValidator : AbstractValidator<GenerateDailyVisitsCommand>
{
    public GenerateDailyVisitsCommandValidator()
    {
        RuleFor(x => x.DaysAhead)
            .InclusiveBetween(1, 14)
            .When(x => x.DaysAhead.HasValue);
    }
}

internal sealed class GenerateDailyVisitsCommandHandler(
    IRoutePlanningReadPort planning,
    IRouteVisitRepository visits,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<GenerateDailyVisitsCommand, GenerateDailyVisitsResponse>
{
    public Task<Result<GenerateDailyVisitsResponse>> Handle(
        GenerateDailyVisitsCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            DateOnly start = request.Day ?? DateOnly.FromDateTime(clock.UtcNow);
            int daysAhead = Math.Clamp(request.DaysAhead ?? 1, 1, 14);
            IReadOnlyList<PlanningRoute> routes = await planning.ListRoutesAsync(ct);
            IReadOnlyList<PlanningVisitor> visitors = await planning.ListVisitorsAsync(ct);
            IReadOnlyList<PlanningSchedule> schedules = await planning.ListSchedulesAsync(ct);
            IReadOnlyList<PlanningStop> stops = await planning.ListStopsAsync(ct);

            var dayResults = new List<GenerateDailyVisitsDayResult>();
            int plannedTotal = 0;
            int createdTotal = 0;
            int existingTotal = 0;
            DateTime now = clock.UtcNow;

            for (int offset = 0; offset < daysAhead; offset++)
            {
                DateOnly day = start.AddDays(offset);
                IReadOnlyList<PlanningExceptionRule> exceptions =
                    await planning.ListExceptionsAsync(day, ct);
                IReadOnlyList<PlannedVisit> planned = RoutePlanningPolicy.Plan(
                    day,
                    schedules,
                    routes,
                    visitors,
                    stops,
                    exceptions);
                IReadOnlyList<ExistingVisitKey> existingKeys =
                    await planning.ListExistingVisitKeysAsync(day, ct);
                IReadOnlyList<PlannedVisit> missing =
                    RoutePlanningPolicy.MissingVisits(planned, existingKeys);

                int created = 0;
                int existing = planned.Count - missing.Count;
                foreach (PlannedVisit row in missing)
                {
                    string clientKey =
                        $"plan:{row.VisitorId:D}:{row.StoreId:D}:{row.VisitDate:yyyy-MM-dd}";
                    RouteVisit? byClient = await visits.GetByClientOperationAsync(clientKey, ct);
                    if (byClient is not null)
                    {
                        existing++;
                        continue;
                    }

                    Result<RouteVisit> insert = RouteVisit.Plan(
                        row.RouteId,
                        row.VisitorId,
                        row.StoreId,
                        row.CustomerId,
                        row.VisitDate.ToDateTime(TimeOnly.MinValue),
                        row.Sequence,
                        clientKey,
                        now);
                    if (insert.IsFailure)
                    {
                        return Result.Failure<GenerateDailyVisitsResponse>(insert.Error);
                    }

                    visits.Insert(insert.Value);
                    created++;
                }

                dayResults.Add(new GenerateDailyVisitsDayResult(day, planned.Count, created, existing));
                plannedTotal += planned.Count;
                createdTotal += created;
                existingTotal += existing;
            }

            return new GenerateDailyVisitsResponse(dayResults, plannedTotal, createdTotal, existingTotal);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);
}

public sealed record SubmitAssistedOrderCommand(Guid SubjectId, Guid VisitId, string ClientOperationId)
    : ICommand<FieldSalesResourceResponse>;

internal sealed class SubmitAssistedOrderCommandValidator : AbstractValidator<SubmitAssistedOrderCommand>
{
    public SubmitAssistedOrderCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.ClientOperationId).NotEmpty().MaximumLength(160);
    }
}

internal sealed class SubmitAssistedOrderCommandHandler(
    IVisitorProfileRepository visitorProfiles,
    IRouteVisitRepository visits,
    IAssistedOrderRepository orders,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SubmitAssistedOrderCommand, FieldSalesResourceResponse>
{
    public Task<Result<FieldSalesResourceResponse>> Handle(
        SubmitAssistedOrderCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
                visitorProfiles,
                request.SubjectId,
                ct);
            if (visitor.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
            }

            AssistedOrder? existing = await orders.GetByClientOperationAsync(request.ClientOperationId, ct);
            if (existing is not null)
            {
                return existing.VisitorId == visitor.Value.Id && existing.VisitId == request.VisitId
                    ? new FieldSalesResourceResponse(existing.Id, true)
                    : Result.Failure<FieldSalesResourceResponse>(FieldSalesErrors.IdempotencyConflict);
            }

            RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, ct);
            if (visit is null)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
            }

            Result<AssistedOrder> submitted = AssistedOrder.Submit(
                request.VisitId,
                visit.CustomerId,
                visit.StoreId,
                visitor.Value.Id,
                request.ClientOperationId,
                clock.UtcNow);
            if (submitted.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(submitted.Error);
            }

            orders.Insert(submitted.Value);
            return new FieldSalesResourceResponse(submitted.Value.Id, false);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);
}
