using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantPhase1CartSafetyTests
{
    private static readonly Guid OpportunityId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProductId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OtherProductId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void History_keeps_the_recorded_quantity()
    {
        (Guid ProductId, int Quantity)[] lines = AssistantToolRegistry.ReadHistoryLines(
            $$"""[{"productId":"{{ProductId}}","quantity":24,"seenIn":2,"occasionCount":3}]""");

        Assert.Single(lines);
        Assert.Equal(ProductId, lines[0].ProductId);
        Assert.Equal(24, lines[0].Quantity);
    }

    [Fact]
    public void History_without_quantity_is_not_written_as_one()
    {
        (Guid ProductId, int Quantity)[] lines = AssistantToolRegistry.ReadHistoryLines(
            $$"""[{"productId":"{{ProductId}}","seenIn":2}]""");

        Assert.Empty(lines);
    }

    [Fact]
    public void Draft_reads_only_draft_lines_and_keeps_sixty()
    {
        string linesJson = string.Join(',', Enumerable.Range(0, 60).Select(index =>
            $$"""{"productId":"{{Guid.Parse($"aaaaaaaa-aaaa-aaaa-aaaa-{index:D12}")}}","quantity":2}"""));
        string visit = $$"""{"id":"{{OpportunityId}}","draftLinesJson":[{{linesJson}}]}""";

        (Guid ProductId, int Quantity)[] lines = AssistantToolRegistry.ReadDraftLines(visit);

        Assert.Equal(60, lines.Length);
        Assert.All(lines, line => Assert.Equal(2, line.Quantity));
    }

    [Fact]
    public void Draft_of_twenty_five_is_not_cut_to_twenty_four()
    {
        string linesJson = string.Join(',', Enumerable.Range(0, 25).Select(index =>
            $$"""{"productId":"{{Guid.Parse($"bbbbbbbb-bbbb-bbbb-bbbb-{index:D12}")}}","quantity":1}"""));

        Assert.Equal(25, AssistantToolRegistry.ReadDraftLines($$"""{"draftLinesJson":[{{linesJson}}]}""").Length);
    }

    [Fact]
    public void Empty_draft_adds_nothing()
    {
        Assert.Empty(AssistantToolRegistry.ReadDraftLines("""{"draftLinesJson":[]}"""));
    }

    [Fact]
    public void Opportunity_id_is_not_treated_as_a_product_id()
    {
        Guid[] ids = [.. AssistantToolRegistry.ReadOpportunityProductIds(
            $$"""[{"id":"{{OpportunityId}}","productId":"{{ProductId}}"}]""")];

        Assert.Equal([ProductId], ids);
    }

    [Fact]
    public void Previous_offer_reads_nested_product_id()
    {
        string json = "{\"items\":[{\"id\":\"" + OpportunityId + "\",\"product\":{\"id\":\"" + OtherProductId + "\"}}]}";
        Guid[] ids = [.. AssistantToolRegistry.ReadOfferProductIds(json)];

        Assert.Equal([OtherProductId], ids);
    }

    [Fact]
    public void Promotion_only_shelf_drops_unconfirmed_discount()
    {
        Guid[] ids = [.. AssistantToolRegistry.ReadConfirmedShelfLines(
            $$"""{"items":[{"productId":"{{ProductId}}","discountConfirmed":true},{"productId":"{{OtherProductId}}","discountConfirmed":false}]}""",
            promotionOnly: true)];

        Assert.Equal([ProductId], ids);
    }

    [Fact]
    public void Normalize_requires_added_quantity_evidence()
    {
        string json = AssistantOrderingQueries.NormalizeAddJson(
            """{"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd","added":[],"skipped":[],"replayed":true}""");

        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("unknown", document.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public void Normalize_marks_twelve_added_as_complete()
    {
        string json = AssistantOrderingQueries.NormalizeAddJson(
            $$"""{"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd","added":[{"productId":"{{ProductId}}","quantity":12}],"skipped":[],"replayed":false}""");

        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.True(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("complete", document.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public void Malformed_add_payload_is_not_change_evidence()
    {
        Assert.False(AssistantCartMutation.HasChangeEvidence("not-json"));
    }
}
