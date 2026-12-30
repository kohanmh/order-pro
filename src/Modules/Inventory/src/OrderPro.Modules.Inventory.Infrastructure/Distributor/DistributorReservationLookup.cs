using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor;

internal sealed class DistributorReservationLookup(IDbConnectionFactory dbConnectionFactory) : IDistributorReservationLookup
{
    public async Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        await using System.Data.Common.DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int count = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                SELECT COUNT(1)
                FROM inventory.DistributorOrderReservations
                WHERE OrderId = @OrderId
                """,
                new { OrderId = orderId },
                cancellationToken: cancellationToken));
        return count > 0;
    }

    public async Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken = default)
    {
        await using System.Data.Common.DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int count = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                SELECT COUNT(1)
                FROM inventory.DistributorOrderReservations
                WHERE OrderLineId = @OrderLineId
                """,
                new { OrderLineId = orderLineId },
                cancellationToken: cancellationToken));
        return count > 0;
    }
}
