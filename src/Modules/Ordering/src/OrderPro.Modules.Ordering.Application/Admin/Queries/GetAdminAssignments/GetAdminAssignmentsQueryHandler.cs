using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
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
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.DeliveryStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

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
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.DriverId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.Status, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.RecipientName, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.FailureReason, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND a.Status IN @Statuses)
                  )
            ORDER BY a.AssignedAtUtc DESC, a.Id DESC;
            """;

        List<AdminAssignmentResponse> rows = (await connection.QueryAsync<AdminAssignmentResponse>(
            new CommandDefinition(sql,
            new
            {
                request.DriverId,
                Search = search,
                HasStatusMatch = hasStatusMatch ? 1 : 0,
                Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
            }, cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.Delivery(row.Status) })
            .ToArray();
    }
}
