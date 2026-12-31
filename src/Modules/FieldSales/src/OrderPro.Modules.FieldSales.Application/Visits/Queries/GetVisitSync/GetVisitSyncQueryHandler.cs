using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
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

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;

internal sealed class GetVisitSyncQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    IVisitQueryRepository queries)
    : IQueryHandler<GetVisitSyncQuery, VisitSyncPageResponse>
{
    public async Task<Result<VisitSyncPageResponse>> Handle(
        GetVisitSyncQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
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
        List<RouteVisitResponse> rows = await queries.GetVisitSyncAsync(visitorId, afterUtc, afterId, take, cancellationToken);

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
