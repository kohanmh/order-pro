using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class RouteStore : Entity
{
    private RouteStore()
    {
    }

    public Guid Id { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid CustomerId { get; private set; }
    public int Sequence { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool StoreIsActive { get; private set; } = true;
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public string NfcTagUid { get; private set; } = string.Empty;
    public string QrCode { get; private set; } = string.Empty;

    public SalesRoute Route { get; private set; } = null!;

    public static Result<RouteStore> Create(Guid routeId, Guid storeId, int sequence)
    {
        var store = new RouteStore { Id = Guid.NewGuid() };
        Result membership = store.ConfigureMembership(routeId, storeId, sequence);
        return membership.IsFailure ? Result.Failure<RouteStore>(membership.Error) : store;
    }

    public Result ConfigureMembership(Guid routeId, Guid storeId, int sequence)
    {
        if (routeId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.RouteAndStoreRequired);
        }

        if (sequence < 0)
        {
            return Result.Failure(SalesRouteErrors.InvalidSequence);
        }

        RouteId = routeId;
        StoreId = storeId;
        Sequence = sequence;
        return Result.Success();
    }

    public Result ConfigureTrustedStore(
        Guid customerId,
        decimal? latitude,
        decimal? longitude,
        string? nfcTagUid,
        string? qrCode)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.CustomerRequired);
        }

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            return Result.Failure(SalesRouteErrors.InvalidCoordinates);
        }

        string nfc = (nfcTagUid ?? string.Empty).Trim();
        string qr = (qrCode ?? string.Empty).Trim();
        if (nfc.Length > 64 || qr.Length > 64)
        {
            return Result.Failure(SalesRouteErrors.VerificationReferenceTooLong);
        }

        CustomerId = customerId;
        Latitude = latitude;
        Longitude = longitude;
        NfcTagUid = nfc;
        QrCode = qr;
        return Result.Success();
    }

    public void ConfigureAvailability(bool membershipIsActive, bool storeIsActive)
    {
        IsActive = membershipIsActive;
        StoreIsActive = storeIsActive;
    }
}

public sealed class RouteSchedule : Entity
{
    private RouteSchedule()
    {
    }

    public Guid Id { get; private set; }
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
        var schedule = new RouteSchedule { Id = Guid.NewGuid() };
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

public enum ScheduleExceptionAction
{
    Skip,
    Reassign
}

#pragma warning disable CA1711, S2166 // Mirrors the established Django domain term, not a CLR exception.
public sealed class ScheduleException : Entity
{
    private ScheduleException()
    {
    }

    public Guid Id { get; private set; }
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
        var exception = new ScheduleException
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now
        };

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
