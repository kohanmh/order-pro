using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

#pragma warning disable CA1711, S2166 // Mirrors the established Django domain term, not a CLR exception.
public sealed class ScheduleException : Entity<Guid>
{
    private ScheduleException()
    {
    }

    private ScheduleException(Guid id, DateTime createdAtUtc)
        : base(id)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public DateOnly Date { get; private set; }
    public Guid? RouteId { get; private set; }
    public Guid? VisitorId { get; private set; }
    public ScheduleExceptionAction Action { get; private set; }
    public Guid? ReplacementVisitorId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ScheduleException> Create(
        DateOnly date,
        Guid? routeId,
        Guid? visitorId,
        ScheduleExceptionAction action,
        Guid? replacement,
        string reason,
        DateTime now)
    {
        var exception = new ScheduleException(Guid.NewGuid(), now);

        Result configured = exception.Configure(date, routeId, visitorId, action, replacement, reason);
        return configured.IsFailure ? Result.Failure<ScheduleException>(configured.Error) : exception;
    }

    public Result Configure(
        DateOnly date,
        Guid? routeId,
        Guid? visitorId,
        ScheduleExceptionAction action,
        Guid? replacement,
        string reason)
    {
        if (routeId is null && visitorId is null)
        {
            return Result.Failure(SalesRouteErrors.RouteOrVisitorRequired);
        }

        string trimmed = (reason ?? string.Empty).Trim();
        if (trimmed.Length > 200)
        {
            return Result.Failure(SalesRouteErrors.ReasonTooLong);
        }

        Date = date;
        RouteId = routeId;
        VisitorId = visitorId;
        Action = action;
        ReplacementVisitorId = replacement;
        Reason = trimmed;
        return Result.Success();
    }
}
#pragma warning restore CA1711, S2166
