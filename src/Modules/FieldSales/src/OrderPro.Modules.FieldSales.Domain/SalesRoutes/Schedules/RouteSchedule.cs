using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class RouteSchedule : Entity<Guid>
{
    private RouteSchedule()
    {
    }

    private RouteSchedule(Guid id)
        : base(id)
    {
    }

    public Guid RouteId { get; private set; }
    public Guid VisitorId { get; private set; }
    public int Weekday { get; private set; }
    public int CycleWeeks { get; private set; }
    public int CycleOffset { get; private set; }
    public bool IsRecurring { get; private set; } = true;
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public SalesRoute Route { get; private set; } = null!;

    public static Result<RouteSchedule> Create(Guid routeId, Guid visitorId, int weekday, int weeks, int offset, bool isRecurring, DateOnly? startDate, DateOnly? endDate)
    {
        var schedule = new RouteSchedule(Guid.NewGuid());
        Result configured = schedule.Configure(routeId, visitorId, weekday, weeks, offset, isRecurring, startDate, endDate, true);
        return configured.IsFailure ? Result.Failure<RouteSchedule>(configured.Error) : schedule;
    }

    public Result Configure(Guid routeId, Guid visitorId, int weekday, int weeks, int offset, bool isRecurring, DateOnly? startDate, DateOnly? endDate, bool isActive)
    {
        if (routeId == Guid.Empty || visitorId == Guid.Empty || weekday is < 0 or > 6 || weeks is < 1 or > 8 || offset < 0 || offset >= weeks || startDate is null || endDate is not null && endDate < startDate)
        {
            return Result.Failure(SalesRouteErrors.InvalidCadence);
        }

        RouteId = routeId;
        VisitorId = visitorId;
        Weekday = weekday;
        CycleWeeks = weeks;
        CycleOffset = offset;
        IsRecurring = isRecurring;
        StartDate = startDate;
        EndDate = endDate;
        IsActive = isActive;
        return Result.Success();
    }

    public void Archive() => IsActive = false;

    public bool OccursOn(DateOnly date)
    {
        if (!IsActive)
        {
            return false;
        }

        if (StartDate is not null && date < StartDate.Value)
        {
            return false;
        }

        if (EndDate is not null && date > EndDate.Value)
        {
            return false;
        }

        if (!IsRecurring)
        {
            return StartDate == date;
        }

        int saturdayFirst = ((int)date.DayOfWeek + 1) % 7;
        if (saturdayFirst != Weekday)
        {
            return false;
        }

        int week = System.Globalization.ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue));
        return week % CycleWeeks == CycleOffset;
    }
}
#pragma warning restore CA1711, S2166
