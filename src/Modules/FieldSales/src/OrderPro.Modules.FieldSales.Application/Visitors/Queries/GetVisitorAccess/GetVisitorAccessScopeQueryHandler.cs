using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;

internal sealed class GetVisitorAccessScopeQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorAccessScopeQuery, VisitorAccessScopeResponse>
{
    public async Task<Result<VisitorAccessScopeResponse>> Handle(
        GetVisitorAccessScopeQuery request,
        CancellationToken cancellationToken)
    {
        Visitor? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return Empty();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT 
                stop.CustomerId, 
                stop.StoreId, 
                schedule.IsActive AS ScheduleIsActive,
                route.IsActive AS RouteIsActive, 
                stop.IsActive AS MembershipIsActive, 
                stop.StoreIsActive
            FROM [fieldsales].RouteSchedules AS schedule
            INNER JOIN [fieldsales].SalesRoutes AS route ON route.Id = schedule.RouteId
            INNER JOIN [fieldsales].RouteStores AS stop ON stop.RouteId = schedule.RouteId
            WHERE schedule.VisitorId = @VisitorId;
            """;

        List<GrantRow> rows = (await connection.QueryAsync<GrantRow>(new CommandDefinition(
            sql,
            new { VisitorId = profile.Id }, cancellationToken: cancellationToken))).AsList();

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

    private sealed record GrantRow(
        Guid CustomerId,
        Guid StoreId,
        bool ScheduleIsActive,
        bool RouteIsActive,
        bool MembershipIsActive,
        bool StoreIsActive);
}

