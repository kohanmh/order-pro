using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase3SearchCartTests
{
    [Fact]
    public void Persian_and_arabic_digits_parse_as_quantity()
    {
        AssistantParsedRequestLine line = AssistantRequestLineParser.ParseOne("۱۲ کارتن رب");
        Assert.Equal(12, line.Amount);
        Assert.Equal("رب", line.Query);
    }

    [Fact]
    public void Arabic_yeh_and_kaf_normalize_before_grouping()
    {
        IReadOnlyList<string> groups = AssistantQueryGroups.Split("شير و روغن");
        Assert.Equal(["شیر", "روغن"], groups);
    }

    [Fact]
    public void Compound_name_with_and_stays_one_group()
    {
        IReadOnlyList<string> groups = AssistantQueryGroups.Split("شامپو گیاهی و کودک");
        Assert.Single(groups);
    }

    [Fact]
    public void Missing_carton_factor_is_not_treated_as_one()
    {
        OrderPro.BuildingBlocks.Domain.Result<int> converted = AssistantCartQuantity.ToBaseQuantity(1, AssistantQuantityUnit.Carton, piecesPerCarton: 0);
        Assert.True(converted.IsFailure);
        Assert.Equal("Assistant.PackagingAmbiguous", converted.Error.Code);
    }

    [Fact]
    public void Availability_keeps_more_than_twenty_four_ids()
    {
        Guid[] ids = [.. Enumerable.Range(0, 25).Select(_ => Guid.NewGuid())];
        string json = "{\"product_ids\":[" + string.Join(",", ids.Select(id => $"\"{id}\"")) + "]}";
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(25, AssistantCartPurchase.ReadProductIds(document.RootElement).Length);
    }

    [Fact]
    public void Ledger_treats_reordered_json_properties_as_the_same_call()
    {
        var ledger = new ToolCallLedger();
        Assert.True(ledger.TryBegin("add_to_cart", """{"quantity":1,"product_id":"a"}"""));
        Assert.False(ledger.TryBegin("add_to_cart", """{"product_id":"a","quantity":1}"""));
        Assert.True(ledger.TryBegin("add_to_cart", """{"product_id":"b","quantity":1}"""));
    }
}
