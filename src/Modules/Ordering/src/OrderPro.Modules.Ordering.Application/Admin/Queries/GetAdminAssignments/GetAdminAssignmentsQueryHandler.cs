using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminAssignments;

internal sealed class GetAdminAssignmentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminAssignmentsQuery, IReadOnlyList<AdminAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<AdminAssignmentResponse>>> Handle(
        GetAdminAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (250)
                a.Id,
                a.OrderId,
                a.DriverId,
                a.Status,
                a.AssignedAtUtc,
                a.ProofObjectKey,
                a.ProofContentType,
                a.RecipientName,
                a.FailureReason
            FROM [ordering].DeliveryAssignments AS a
            WHERE (@DriverId IS NULL OR a.DriverId = @DriverId)
            ORDER BY a.AssignedAtUtc DESC, a.Id DESC;
            """;

        List<AdminAssignmentResponse> rows = (await connection.QueryAsync<AdminAssignmentResponse>(
            new CommandDefinition(sql,
            new { request.DriverId }, cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.Delivery(row.Status) })
            .ToArray();
    }
}
