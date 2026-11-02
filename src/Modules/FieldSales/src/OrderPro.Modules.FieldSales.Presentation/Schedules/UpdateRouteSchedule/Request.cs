namespace OrderPro.Modules.FieldSales.Presentation.Schedules.UpdateRouteSchedule;

internal sealed class Request
{
    public Guid RouteId { get; init; }
    public Guid VisitorId { get; init; }
    public int Weekday { get; init; }
    public int CycleWeeks { get; init; }
    public int CycleOffset { get; init; }
    public bool IsRecurring { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public bool IsActive { get; init; } = true;
    public string RowVersion { get; init; } = string.Empty;
}
