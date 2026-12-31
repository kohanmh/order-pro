using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorQueryRepository
{
    public async Task<ProfileRow?> GetVisitorProfileAsync(Guid visitorId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.Id,
                p.UserId,
                p.Code,
                p.SupervisorId,
                supervisor.Code AS SupervisorName,
                p.SalesLineId,
                line.Name AS SalesLineName,
                p.VendorBranchId
            FROM [fieldsales].VisitorProfiles AS p
            LEFT JOIN [fieldsales].VisitorProfiles AS supervisor ON supervisor.Id = p.SupervisorId
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = p.SalesLineId
            WHERE p.Id = @Id;
            """;

        ProfileRow? row = await executor.QuerySingleOrDefaultAsync<ProfileRow>(QueryConsistency.Strong, "fieldsales.GetVisitorProfile.QuerySingleOrDefaultAsync", sql,
                new { Id = visitorId },
                cancellationToken);
        return row;
    }
}
