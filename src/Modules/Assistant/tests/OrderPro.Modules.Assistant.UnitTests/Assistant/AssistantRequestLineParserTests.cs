using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantRequestLineParserTests
{
    [Fact]
    public void ParseGroups_splits_multi_item_with_units()
    {
        IReadOnlyList<AssistantParsedRequestLine> lines = AssistantRequestLineParser.ParseGroups(
            "دو کارتن رب تبرک، سه باکس نوشابه مشکی و چهار کارتن تن ماهی اقتصادی");

        Assert.Equal(3, lines.Count);
        Assert.Equal("رب تبرک", lines[0].Query);
        Assert.Equal(2m, lines[0].Amount);
        Assert.Equal(AssistantQuantityUnit.Carton, lines[0].Unit);
        Assert.Equal("نوشابه مشکی", lines[1].Query);
        Assert.Equal(3m, lines[1].Amount);
        Assert.Equal(AssistantQuantityUnit.Carton, lines[1].Unit);
        Assert.Equal("تن ماهی اقتصادی", lines[2].Query);
        Assert.Equal(4m, lines[2].Amount);
        Assert.Equal(AssistantQuantityUnit.Carton, lines[2].Unit);
    }

    [Fact]
    public void ParseOne_keeps_plain_query_without_quantity()
    {
        AssistantParsedRequestLine line = AssistantRequestLineParser.ParseOne("شامپو گیاهی");
        Assert.Equal("شامپو گیاهی", line.Query);
        Assert.Null(line.Amount);
        Assert.Null(line.Unit);
    }
}
