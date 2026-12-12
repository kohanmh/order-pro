using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantShownProductListTests
{
    [Fact]
    public void FromHistory_keeps_search_order_and_availability_flags()
    {
        var oil = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var powder = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var missing = Guid.Parse("33333333-3333-3333-3333-333333333333");
        ConversationMessage search = ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "c1",
            "search_products",
            """{"query":"روغن"}""",
            $$"""{"success":true,"items":[{"productId":"{{oil}}","name":"روغن"},{"productId":"{{powder}}","name":"پودر"},{"productId":"{{missing}}","name":"ناموجود"}]}""",
            DateTime.UtcNow).Value;
        ConversationMessage availability = ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "c2",
            "check_availability",
            """{"product_ids":[]}""",
            $$"""{"success":true,"items":[{"productId":"{{oil}}","orderable":true},{"productId":"{{powder}}","orderable":true},{"productId":"{{missing}}","orderable":false}]}""",
            DateTime.UtcNow).Value;

        IReadOnlyList<ShownProductEntry> shown = AssistantShownProductList.FromHistory([search, availability]);

        Assert.Equal([oil, powder, missing], shown.Select(item => item.ProductId));
        Assert.Equal([oil, powder], AssistantShownProductList.OrderableIds(shown).OrderBy(id => id));
        Assert.DoesNotContain(missing, AssistantShownProductList.OrderableIds(shown));
    }
}
