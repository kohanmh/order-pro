using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;

internal sealed class GetVisitSyncQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitSyncQuery, VisitSyncPageResponse>
{
    public async Task<Result<VisitSyncPageResponse>> Handle(
        GetVisitSyncQuery request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);

        if (visitor.IsFailure)
        {
            return Result.Failure<VisitSyncPageResponse>(visitor.Error);
        }

        Result<(DateTime? After, Guid AfterId)> cursor = Decode(request.Cursor);
        if (cursor.IsFailure)
        {
            return Result.Failure<VisitSyncPageResponse>(cursor.Error);
        }

        int limit = FieldSalesLimit.Clamp(request.Limit, 100, 200);
        int take = limit + 1;
        Guid visitorId = visitor.Value.Id;
        DateTime? afterUtc = cursor.Value.After;
        Guid afterId = cursor.Value.AfterId;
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
            WHERE v.VisitorId = @VisitorId
              AND (
                    @AfterUtc IS NULL
                    OR v.UpdatedAtUtc > @AfterUtc
                    OR (v.UpdatedAtUtc = @AfterUtc AND v.Id > @AfterId)
                  )
            ORDER BY v.UpdatedAtUtc, v.Id
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        List<RouteVisitResponse> rows = (await connection.QueryAsync<RouteVisitSqlRow>(new CommandDefinition(
            sql,
            new
            {
                VisitorId = visitorId,
                AfterUtc = afterUtc,
                AfterId = afterId,
                Take = take
            }, cancellationToken: cancellationToken))).AsList()
            .ConvertAll(row => row.ToResponse());

        bool hasMore = rows.Count > limit;
        if (hasMore)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        RouteVisitResponse? last = rows.Count == 0 ? null : rows[^1];
        return new VisitSyncPageResponse(
            rows,
            last is null ? request.Cursor : Encode(last.UpdatedAtUtc, last.Id),
            hasMore);
    }

    private static string Encode(DateTime time, Guid id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{time.Ticks}:{id:D}"));

    private static Result<(DateTime? After, Guid AfterId)> Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, Guid.Empty);
        }

        try
        {
            string[] parts = Encoding.UTF8.GetString(Convert.FromBase64String(value)).Split(':');
            var after = new DateTime(long.Parse(parts[0], CultureInfo.InvariantCulture), DateTimeKind.Utc);
            return after.Year < 1753
                ? (null, Guid.Empty)
                : (after, Guid.Parse(parts[1]));
        }
        catch (Exception exception) when (exception is FormatException or IndexOutOfRangeException
            or ArgumentException or OverflowException)
        {
            return Result.Failure<(DateTime? After, Guid AfterId)>(FieldSalesErrors.InvalidCursor);
        }
    }
}
