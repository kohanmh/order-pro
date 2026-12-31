namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;

internal sealed record GrantRow(
    Guid CustomerId,
    Guid StoreId,
    bool ScheduleIsActive,
    bool RouteIsActive,
    bool MembershipIsActive,
    bool StoreIsActive);
