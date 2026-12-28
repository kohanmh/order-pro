using OrderPro.Modules.Assistant.Application.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantToolResultTests
{
    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"id\":\"product-1\"}]")]
    public void ReadSuccess_accepts_array_read_payloads(string json)
    {
        Assert.True(AssistantToolRegistry.ReadSuccess(json));
    }

    [Fact]
    public void ReadSuccess_rejects_null_payload()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("null"));
    }

    [Fact]
    public void ReadSuccess_honors_explicit_failure_flag()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("{\"success\":false}"));
        Assert.True(AssistantToolRegistry.ReadSuccess("{\"success\":true}"));
    }

    [Fact]
    public void ReadSuccess_does_not_treat_malformed_tool_payload_as_success()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("not-json"));
    }

    [Fact]
    public void ReadSuccess_rejects_cart_change_without_added_lines()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("""{"success":true,"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd","replayed":true}"""));
        Assert.True(AssistantToolRegistry.ReadSuccess("""{"added":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","quantity":12}]}"""));
    }
}
