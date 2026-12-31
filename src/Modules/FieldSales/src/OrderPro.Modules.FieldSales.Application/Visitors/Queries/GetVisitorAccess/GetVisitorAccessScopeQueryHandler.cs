using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;

internal sealed class GetVisitorAccessScopeQueryHandler(
    IVisitorQueryRepository visitorProfiles)
    : IQueryHandler<GetVisitorAccessScopeQuery, VisitorAccessScopeResponse>
{
    public async Task<Result<VisitorAccessScopeResponse>> Handle(
        GetVisitorAccessScopeQuery request,
        CancellationToken cancellationToken)
    {
        VisitorScopeRow? profile = await visitorProfiles.FindSubjectAsync(request.SubjectId, false, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return Empty();
        }

        List<GrantRow> rows = await visitorProfiles.GetVisitorAccessScopeAsync(profile.Id, cancellationToken);

        VisitorRouteAccessScope scope = VisitorRouteAccessPolicy.Resolve(
            true,
            rows.Select(row => new VisitorRouteGrant(
                row.CustomerId,
                row.StoreId,
                row.ScheduleIsActive,
                row.RouteIsActive,
                row.MembershipIsActive,
                row.StoreIsActive)));

        return new VisitorAccessScopeResponse(
            scope.IsFieldVisitor,
            scope.IsCustomerMember,
            scope.CanViewWallet,
            scope.CanViewAllFinancials,
            scope.CanViewAllOrders,
            scope.CustomerIds.ToArray(),
            scope.StoreIds.ToArray());
    }

    private static VisitorAccessScopeResponse Empty() =>
        new(false, false, false, false, false, [], []);


}

