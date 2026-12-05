using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

internal sealed class GetVisitorVisitsQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitorVisitsQuery, IReadOnlyList<RouteVisitResponse>>
{
    public async Task<Result<IReadOnlyList<RouteVisitResponse>>> Handle(
        GetVisitorVisitsQuery request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<RouteVisitResponse>>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
            WHERE v.VisitorId = @VisitorId AND (@Day IS NULL OR v.VisitDate = @Day)
            ORDER BY v.VisitDate, v.Sequence, v.Id;
            """;

        List<RouteVisitResponse> rows = (await connection.QueryAsync<RouteVisitSqlRow>(new CommandDefinition(
            sql,
            new
            {
                VisitorId = visitor.Value.Id,
                Day = request.Day?.ToDateTime(TimeOnly.MinValue)
            }, cancellationToken: cancellationToken))).AsList()
            .ConvertAll(row => row.ToResponse());
        return rows;
    }
}
