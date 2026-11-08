using OrderPro.Modules.Assistant.Infrastructure.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantToolResultTests
{
    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"id\":\"product-1\"}]")]
    [InlineData("null")]
    public void ReadSuccess_accepts_non_object_success_payloads(string json)
    {
        Assert.True(AssistantToolRegistry.ReadSuccess(json));
    }

    [Fact]
    public void ReadSuccess_honors_explicit_failure_flag()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("{\"success\":false}"));
        Assert.True(AssistantToolRegistry.ReadSuccess("{\"success\":true}"));
    }

    [Fact]
    public void ReadSuccess_does_not_turn_malformed_tool_payload_into_a_runner_crash()
    {
        Assert.True(AssistantToolRegistry.ReadSuccess("not-json"));
    }
}
