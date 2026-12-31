using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorLocationQueryRepository
{
    public async Task<int> GetVisitorLocationHistoryOwnerAsync(GetVisitorLocationHistoryQuery request, CancellationToken cancellationToken)
    {
        const string visitorSql =
            "SELECT COUNT(1) FROM [fieldsales].VisitorProfiles WHERE Id = @VisitorId;";
        int visitorExists = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "fieldsales.GetVisitorLocationHistoryOwner.ExecuteScalarAsync", visitorSql,
            new { request.VisitorId },
            cancellationToken);
        return visitorExists;
    }
}
