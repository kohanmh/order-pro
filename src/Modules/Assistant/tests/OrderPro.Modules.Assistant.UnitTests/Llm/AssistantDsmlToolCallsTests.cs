using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Infrastructure.Llm;

namespace OrderPro.Modules.Assistant.UnitTests.Llm;

public sealed class AssistantDsmlToolCallsTests
{
    [Fact]
    public void TryParse_reads_add_to_cart_invoke()
    {
        const string markup = """
            < | DSML | tool_calls>
            < | DSML | invoke name="add_to_cart">
            < | DSML | parameter name="product_id" string="true">aa95b5c5-d51f-13ce-cdf2-a9ac4b981958</ | DSML | parameter>
            < | DSML | parameter name="quantity" string="false">1</ | DSML | parameter>
            </ | DSML | invoke>
            </ | DSML | tool_calls>
            """;

        Assert.True(AssistantDsmlToolCalls.TryParse(markup, out IReadOnlyList<LlmToolCall> calls, out string visible));
        Assert.Single(calls);
        Assert.Equal("add_to_cart", calls[0].Name);
        Assert.Contains("aa95b5c5-d51f-13ce-cdf2-a9ac4b981958", calls[0].ArgumentsJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"quantity\":1", calls[0].ArgumentsJson, StringComparison.Ordinal);
        Assert.Equal(string.Empty, visible);
    }

    [Fact]
    public void TryParse_reads_product_ids_array()
    {
        const string markup = """
            < | DSML | tool_calls>
            < | DSML | invoke name="get_product_prices">
            < | DSML | parameter name="product_ids" string="false">["3cf97625-2009-4c82-9d9a-dc16a13aa18c","aa95b5c5-d51f-13ce-cdf2-a9ac4b981958"]</ | DSML | parameter>
            </ | DSML | invoke>
            </ | DSML | tool_calls>
            """;

        Assert.True(AssistantDsmlToolCalls.TryParse(markup, out IReadOnlyList<LlmToolCall> calls, out _));
        Assert.Equal("get_product_prices", calls[0].Name);
        using var document = JsonDocument.Parse(calls[0].ArgumentsJson);
        Assert.Equal(JsonValueKind.Array, document.RootElement.GetProperty("product_ids").ValueKind);
        Assert.Equal(2, document.RootElement.GetProperty("product_ids").GetArrayLength());
    }

    [Fact]
    public void Merge_keeps_structured_calls_and_strips_markup()
    {
        var existing = new LlmToolCall("call-1", "search_products", """{"query":"روغن"}""");
        LlmCompletion merged = AssistantDsmlToolCalls.Merge(
            "< | DSML | tool_calls>x</ | DSML | tool_calls>قیمت روغن",
            [existing]);

        Assert.Contains(merged.ToolCalls, call => call.Name == "search_products");
        Assert.Equal("قیمت روغن", merged.Content);
    }
}
