using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;

internal sealed class GetWeeklyPlansQueryHandler(
    IDateTimeProvider clock,
    IDateTimeZoneConverter timeZone,
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory,
    ICustomerStoreDirectory storeDirectory)
    : IQueryHandler<GetWeeklyPlansQuery, WeeklyPlansResponse>
{
    private const int MaxWeekOffset = 104;

    public async Task<Result<WeeklyPlansResponse>> Handle(
        GetWeeklyPlansQuery request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<WeeklyPlansResponse>(visitor.Error);
        }

        int weekOffset = Math.Clamp(request.WeekOffset, -MaxWeekOffset, MaxWeekOffset);
        var todayLocal = DateOnly.FromDateTime(timeZone.ToLocal(clock.UtcNow));
        (DateOnly weekStart, DateOnly weekEnd) = IranWeek.Containing(todayLocal.AddDays(weekOffset * 7));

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
              AND v.VisitDate >= @From
              AND v.VisitDate <= @To
            ORDER BY v.VisitDate, v.Sequence, v.Id;
            """;

        List<WeeklyPlanVisitRow> rows = (await connection.QueryAsync<WeeklyPlanVisitRow>(
            new CommandDefinition(
                sql,
                new
                {
                    VisitorId = visitor.Value.Id,
                    From = weekStart.ToDateTime(TimeOnly.MinValue),
                    To = weekEnd.ToDateTime(TimeOnly.MinValue)
                },
                cancellationToken: cancellationToken))).AsList();

        Guid[] storeIds = [.. rows.Select(row => row.StoreId).Distinct()];
        IReadOnlyDictionary<Guid, string> storeNames = storeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await storeDirectory.GetStoreNamesAsync(storeIds, request.AccessToken, cancellationToken);

        List<WeeklyPlanVisitResponse> visits =
        [
            .. rows.Select(row => Map(
                row,
                storeNames.TryGetValue(row.StoreId, out string? name) ? name : string.Empty))
        ];

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length > 0)
        {
            visits =
            [
                .. visits.Where(visit =>
                    visit.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.RouteId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.StoreId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.StoreName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.Status.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.Outcome.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.OutcomeNote.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || visit.Verification.Contains(term, StringComparison.OrdinalIgnoreCase))
            ];
        }

        int done = visits.Count(x => x.Status == "done");
        return new WeeklyPlansResponse(
            weekStart,
            weekEnd,
            weekOffset,
            visits.Count,
            done,
            visits.Count - done,
            visits.Count(x => x.Status == "done" && x.Outcome == "ordered"),
            visits.Count(x => x.Verification == "unverified"),
            visits);
    }

    private static WeeklyPlanVisitResponse Map(WeeklyPlanVisitRow row, string storeName) =>
        new(
            row.Id,
            row.RouteId,
            row.StoreId,
            storeName,
            row.CustomerId,
            DateOnly.FromDateTime(row.VisitDate),
            row.Sequence,
            row.Status,
            row.Outcome,
            row.OutcomeNote,
            row.AssistedOrderId,
            row.AssistedOrderStatus,
            row.StartedAtUtc,
            row.CompletedAtUtc,
            row.UpdatedAtUtc,
            row.Verification,
            row.VerificationStrength,
            row.CheckInDistanceMeters,
            row.NfcReady,
            row.QrReady,
            row.GpsReady);

    private sealed record WeeklyPlanVisitRow(
        Guid Id,
        Guid RouteId,
        Guid StoreId,
        Guid CustomerId,
        DateTime VisitDate,
        int Sequence,
        string Status,
        string Outcome,
        string OutcomeNote,
        Guid? AssistedOrderId,
        string? AssistedOrderStatus,
        DateTime? StartedAtUtc,
        DateTime? CompletedAtUtc,
        DateTime UpdatedAtUtc,
        string Verification,
        string VerificationStrength,
        int? CheckInDistanceMeters,
        bool NfcReady,
        bool QrReady,
        bool GpsReady);
}

file static class IranWeek
{
    /// <summary>Saturday–Friday week that contains <paramref name="day"/>.</summary>
    public static (DateOnly Start, DateOnly End) Containing(DateOnly day)
    {
        int daysFromSaturday = ((int)day.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
        DateOnly start = day.AddDays(-daysFromSaturday);
        return (start, start.AddDays(6));
    }
}
