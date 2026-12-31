using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Deliveries.Queries;

internal sealed class DeliveryAdminQueryRepository(IDapperQueryExecutor<NotificationQueryModule> executor) : IDeliveryAdminQueryRepository
{
    private const string Filters =
        """
        FROM [notification].Deliveries AS d
        WHERE (@Channel IS NULL OR d.Channel = @Channel)
          AND (@Status IS NULL OR d.Status = @Status)
          AND (@CorrelationId IS NULL OR d.CorrelationId = @CorrelationId)
          AND (@FromUtc IS NULL OR d.CreatedAtUtc >= @FromUtc)
          AND (@ToUtc IS NULL OR d.CreatedAtUtc <= @ToUtc)
          AND (
                @Search IS NULL
                OR CONVERT(nvarchar(36), d.Id) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), d.UserId) LIKE N'%' + @Search + N'%'
                OR LOWER(d.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(d.Status) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(d.Provider) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(ISNULL(d.CorrelationId, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(d.ExternalId) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(d.ErrorCode) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(d.Purpose) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(ISNULL(d.LastError, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(ISNULL(d.Destination, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR (@HasUserMatch = 1 AND d.UserId IN @UserIds)
              )
        """;

    public Task<int> CountAsync(DeliveryAdminFilter filter, CancellationToken cancellationToken) =>
        executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "notification.Deliveries.Count", $"SELECT COUNT(1) {Filters};", filter, cancellationToken);

    public Task<IReadOnlyList<DeliveryAdminRow>> ListAsync(DeliveryAdminFilter filter, CancellationToken cancellationToken) =>
        executor.QueryAsync<DeliveryAdminRow>(QueryConsistency.Eventual, "notification.Deliveries.List",
            $"""
             SELECT
                 d.Id,
                 d.Channel,
                 d.Status,
                 d.UserId,
                 d.Provider,
                 d.CorrelationId,
                 d.ExternalId,
                 d.ErrorCode,
                 d.Purpose,
                 d.Destination,
                 d.AttemptCount,
                 d.NextAttemptAtUtc,
                 d.LastError,
                 d.CreatedAtUtc
             {Filters}
             ORDER BY d.CreatedAtUtc DESC, d.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
             """, filter, cancellationToken);
}