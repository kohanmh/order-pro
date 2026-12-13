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

    [Fact]
    public void Latest_list_is_the_default_referent_for_add_all()
    {
        var first = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var secondA = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var secondB = Guid.Parse("33333333-3333-3333-3333-333333333333");
        ConversationMessage older = ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "c1",
            "search_products",
            """{"query":"قدیمی"}""",
            $$"""{"success":true,"items":[{"productId":"{{first}}","name":"قدیمی","orderable":true}]}""",
            DateTime.UtcNow).Value;
        ConversationMessage newer = ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "c2",
            "search_products",
            """{"query":"روغن مایع"}""",
            $$"""{"success":true,"items":[{"productId":"{{secondA}}","name":"روغن۱","orderable":true},{"productId":"{{secondB}}","name":"روغن۲","orderable":true}]}""",
            DateTime.UtcNow).Value;

        IReadOnlyList<ShownProductEntry> shown = AssistantShownProductList.FromHistory([older, newer]);
        Assert.Equal([secondA, secondB], AssistantShownProductList.AllowedIds(shown).OrderBy(id => id));
        Assert.DoesNotContain(first, AssistantShownProductList.AllowedIds(shown));
    }
}
