using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantQueryGroupsTests
{
    [Fact]
    public void Splits_persian_list_into_independent_groups()
    {
        IReadOnlyList<string> groups = AssistantQueryGroups.Split("رب، روغن و شامپو گیاهی");
        Assert.Equal(["رب", "روغن", "شامپو گیاهی"], groups);
    }

    [Fact]
    public void Prefers_explicit_queries_array()
    {
        IReadOnlyList<string> groups = AssistantQueryGroups.Split(
            "ignored",
            ["روغن مایع", "شامپو"]);
        Assert.Equal(["روغن مایع", "شامپو"], groups);
    }
}
