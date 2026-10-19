namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

internal static class VisitorProfileMapper
{
    internal static VisitorProfileResponse Map(VisitorProfile profile) =>
        new(
            profile.Id,
            profile.UserId,
            profile.Code,
            profile.SupervisorId,
            profile.SalesLineId,
            profile.VendorBranchId,
            profile.IsActive,
            profile.CreatedAtUtc,
            Convert.ToBase64String(profile.RowVersion ?? []));

    internal sealed record GrantRow(
        Guid CustomerId,
        Guid StoreId,
        bool ScheduleIsActive,
        bool RouteIsActive,
        bool MembershipIsActive,
        bool StoreIsActive);
}
