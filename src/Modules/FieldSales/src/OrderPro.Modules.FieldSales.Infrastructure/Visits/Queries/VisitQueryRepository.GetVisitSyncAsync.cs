using System.Data;
using Dapper;
using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visits.Queries;

internal sealed partial class VisitQueryRepository
{
    public async Task<List<RouteVisitResponse>> GetVisitSyncAsync(Guid visitorId, DateTime? afterUtc, Guid afterId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                v.Id, v.RouteId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status, v.Outcome, v.OutcomeNote,
                v.AssistedOrderId,
                (SELECT TOP (1) o.Status FROM [fieldsales].AssistedOrders AS o WHERE o.VisitId = v.Id) AS AssistedOrderStatus,
                v.StartedAtUtc, v.CompletedAtUtc, v.UpdatedAtUtc, v.Verification, v.VerificationStrength,
                v.CheckInDistanceMeters,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.NfcTagUid)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS NfcReady,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(rs.QrCode)), '') IS NOT NULL THEN 1 ELSE 0 END AS bit) AS QrReady,
                CAST(CASE WHEN rs.Latitude IS NOT NULL AND rs.Longitude IS NOT NULL THEN 1 ELSE 0 END AS bit) AS GpsReady
            FROM [fieldsales].RouteVisits AS v
            LEFT JOIN [fieldsales].RouteStores AS rs
                ON rs.RouteId = v.RouteId AND rs.StoreId = v.StoreId
            WHERE v.VisitorId = @VisitorId
              AND (
                    @AfterUtc IS NULL
                    OR v.UpdatedAtUtc > @AfterUtc
                    OR (v.UpdatedAtUtc = @AfterUtc AND v.Id > @AfterId)
                  )
            ORDER BY v.UpdatedAtUtc, v.Id
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new DynamicParameters(new
            {
                VisitorId = visitorId,
                AfterUtc = afterUtc,
                AfterId = afterId,
                Take = take
            });
        parameters.Add("AfterUtc", afterUtc, DbType.DateTime2);
        List<RouteVisitResponse> rows = (await executor.QueryAsync<RouteVisitSqlRow>(QueryConsistency.Strong, "fieldsales.GetVisitSync.QueryAsync", sql,
            parameters, cancellationToken)).ToList()
            .ConvertAll(row => row.ToResponse());
        return rows;
    }
}
