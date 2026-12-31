using System.Data;
using Dapper;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Engagement.Infrastructure.DiscountReservations.Queries;

internal sealed class DiscountReservationQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor)
    : IDiscountReservationQueryRepository
{
    public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleAsync(
        DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc, Guid? afterReservationId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@Limit) Id AS ReservationId, OrderId, ExpiresAtUtc
            FROM [engagement].DiscountReservations
            WHERE State=@State AND ExpiresAtUtc < @OlderThanUtc
              AND (@AfterExpires IS NULL OR ExpiresAtUtc > @AfterExpires
                OR (ExpiresAtUtc = @AfterExpires AND Id > @AfterId))
            ORDER BY ExpiresAtUtc, Id;
            """;
        var parameters = new DynamicParameters();
        parameters.Add("State", DiscountReservationState.Reserved.ToString());
        parameters.Add("OlderThanUtc", olderThanUtc, DbType.DateTime2);
        parameters.Add("Limit", Math.Clamp(limit, 1, 100));
        parameters.Add("AfterExpires", afterExpiresAtUtc, DbType.DateTime2);
        parameters.Add("AfterId", afterExpiresAtUtc.HasValue ? afterReservationId!.Value : afterReservationId, DbType.Guid);
        return executor.QueryAsync<EngagementStaleReservation>(QueryConsistency.Strong, "engagement.Reservation.Stale", sql, parameters, cancellationToken);
    }

    public Task<DiscountReservationSnapshot?> GetSnapshotAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT OrderId, State, ExpiresAtUtc, TransitionIdempotencyKey
            FROM [engagement].DiscountReservations WHERE Id=@Id;
            """;
        return executor.QuerySingleOrDefaultAsync<DiscountReservationSnapshot>(QueryConsistency.Strong, "engagement.Reservation.Snapshot", sql, new { Id = id }, cancellationToken);
    }

    public Task<bool> IsCommittedAsync(Guid id, Guid orderId, string commitKey, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1 FROM [engagement].DiscountReservations
                WHERE Id=@Id AND OrderId=@OrderId AND State=@State AND TransitionIdempotencyKey=@CommitKey
            ) THEN 1 ELSE 0 END AS bit);
            """;
        return executor.ExecuteScalarAsync<bool>(QueryConsistency.Strong, "engagement.Reservation.Committed", sql,
            new { Id = id, OrderId = orderId, State = DiscountReservationState.Committed.ToString(), CommitKey = commitKey }, cancellationToken);
    }
}