using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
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
    IVisitorQueryRepository visitorProfiles,
    IVisitQueryRepository queries,
    ICustomerStoreDirectory storeDirectory)
    : IQueryHandler<GetWeeklyPlansQuery, WeeklyPlansResponse>
{
    private const int MaxWeekOffset = 104;

    public async Task<Result<WeeklyPlansResponse>> Handle(
        GetWeeklyPlansQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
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

        List<WeeklyPlanVisitRow> rows = await queries.GetWeeklyPlansAsync(visitor.Value.Id, weekStart, weekEnd, cancellationToken);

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
