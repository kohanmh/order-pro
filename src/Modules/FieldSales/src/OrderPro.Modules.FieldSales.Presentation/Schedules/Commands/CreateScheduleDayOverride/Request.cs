namespace OrderPro.Modules.FieldSales.Presentation.Schedules.CreateScheduleDayOverride;

internal sealed class Request
{
    public DateOnly Date { get; init; }
    public Guid? RouteId { get; init; }
    public Guid? VisitorId { get; init; }
    public string Action { get; init; } = string.Empty;
    public Guid? ReplacementVisitorId { get; init; }
    public string Reason { get; init; } = string.Empty;
}
