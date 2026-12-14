using System.Text.Json;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class GetVisitActivitiesParityTests
{
    [Fact]
    public void Merge_OrdersAndLocalActivities_PreservesDescendingOccurredAtThenId()
    {
        var olderActivityId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var newerOrderId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var newestActivityId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        DateTime t1 = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        DateTime t2 = new(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc);
        DateTime t3 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        List<VisitActivityResponse> activities =
        [
            new(olderActivityId, "visit_started", t1, null),
            new(newestActivityId, "store_entered", t3, null)
        ];

        OrderingVisitOrderSummary[] orders =
        [
            new(newerOrderId, t2, 12_500, "IRR")
        ];

        activities.AddRange(orders.Select(order => new VisitActivityResponse(
            order.Id,
            "order_submitted",
            order.CreatedAtUtc,
            JsonSerializer.Serialize(new { order.TotalMinorUnits, order.Currency }))));

        List<VisitActivityResponse> merged =
        [
            .. activities
                .OrderByDescending(activity => activity.OccurredAtUtc)
                .ThenByDescending(activity => activity.Id)
        ];

        Assert.Equal(
            [newestActivityId, newerOrderId, olderActivityId],
            merged.Select(item => item.Id).ToArray());
        Assert.Equal("order_submitted", merged[1].Action);
        using var metadata = JsonDocument.Parse(merged[1].MetadataJson!);
        Assert.Equal(12_500, metadata.RootElement.GetProperty("TotalMinorUnits").GetInt64());
        Assert.Equal("IRR", metadata.RootElement.GetProperty("Currency").GetString());
    }
}
