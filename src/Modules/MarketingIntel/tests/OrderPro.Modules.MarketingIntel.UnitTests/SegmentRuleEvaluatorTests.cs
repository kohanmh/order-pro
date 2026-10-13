using OrderPro.Modules.MarketingIntel.Application.Segments;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class SegmentRuleEvaluatorTests
{
    [Fact]
    public void Empty_rules_match_all_candidates()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();
        var tracked = CustomerEvent.Track("purchase", null, userId, "{}", now);
        CustomerScore score = CustomerScore.Record(userId, "churn_score", 0.2m, now).Value;

        SegmentPreview empty = SegmentRuleEvaluator.Evaluate("{}", [tracked], [score], now);
        Assert.Equal(1, empty.Count);
        Assert.Contains(userId, empty.UserIds);
    }

    [Fact]
    public void Rfm_and_order_count_rules_filter_candidates()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var customerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var rfm = CustomerRfm.Create(customerId, userId, 12, 4, 250m, 5, 4, 4, "Champions", now);
        var tracked = CustomerEvent.Track("purchase", customerId, userId, "{}", now);

        SegmentPreview preview = SegmentRuleEvaluator.Evaluate(
            """
            {"logic":"and","rules":[
              {"field":"rfm.segment_label","op":"eq","value":"Champions"},
              {"field":"rfm.monetary","op":"gte","value":200},
              {"field":"rfm.recency_days","op":"lt","value":30},
              {"field":"orders.count_days","op":"gte","value":2,"params":{"days":90}}
            ]}
            """,
            [tracked],
            [],
            now,
            [rfm],
            new Dictionary<Guid, int> { [customerId] = 3 },
            new Dictionary<Guid, int> { [userId] = 3 });

        Assert.Equal(2, preview.Count);
        Assert.Contains(customerId, preview.UserIds);
        Assert.Contains(userId, preview.UserIds);

        SegmentPreview missingOrders = SegmentRuleEvaluator.Evaluate(
            """{"logic":"and","rules":[{"field":"orders.count_days","op":"gt","value":0}]}""",
            [tracked],
            [],
            now,
            [rfm],
            new Dictionary<Guid, int>(),
            new Dictionary<Guid, int>());
        Assert.Equal(0, missingOrders.Count);
    }

    [Fact]
    public void Event_and_score_rules_filter_users()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var buyer = Guid.NewGuid();
        var other = Guid.NewGuid();
        var purchase = CustomerEvent.Track("purchase", null, buyer, "{}", now.AddDays(-1));
        var browse = CustomerEvent.Track("browse", null, other, "{}", now.AddDays(-1));
        CustomerScore lowChurn = CustomerScore.Record(buyer, "churn_score", 0.1m, now).Value;
        CustomerScore highChurn = CustomerScore.Record(other, "churn_score", 0.9m, now).Value;

        string json = """
            {"logic":"and","rules":[
              {"field":"events.has_type","op":"eq","value":"purchase","params":{"days":7}},
              {"field":"scores.churn","op":"lt","value":0.5}
            ]}
            """;

        SegmentPreview preview = SegmentRuleEvaluator.Evaluate(json, [purchase, browse], [lowChurn, highChurn], now);
        Assert.Equal(1, preview.Count);
        Assert.Equal(buyer, preview.UserIds[0]);
    }

    [Fact]
    public void Invalid_json_returns_note_without_matches()
    {
        SegmentPreview preview = SegmentRuleEvaluator.Evaluate("{not-json", [], [], DateTime.UtcNow);
        Assert.Equal(0, preview.Count);
        Assert.Contains("invalid-json", preview.ExclusionNotes);
    }
}
