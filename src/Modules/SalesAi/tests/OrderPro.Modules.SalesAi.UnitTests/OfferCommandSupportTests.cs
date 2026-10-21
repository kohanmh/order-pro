using OrderPro.Modules.SalesAi.Application.Offers;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class OfferCommandSupportTests
{
    [Theory]
    [InlineData("sku", OfferKind.Sku)]
    [InlineData("SingleItem", OfferKind.Sku)]
    [InlineData("single_item", OfferKind.Sku)]
    [InlineData("volume_ladder", OfferKind.VolumeLadder)]
    [InlineData("basket", OfferKind.Basket)]
    [InlineData("credit", OfferKind.Credit)]
    [InlineData("CompletionBundle", OfferKind.CompletionBundle)]
    [InlineData("stock_completion", OfferKind.CompletionBundle)]
    public void ParseKind_accepts_python_aliases(string value, OfferKind expected)
    {
        Assert.Equal(expected, OfferCommandSupport.ParseKind(value).Value);
    }

    [Theory]
    [InlineData("Active", OfferStatus.Active)]
    [InlineData("active", OfferStatus.Active)]
    [InlineData("draft", OfferStatus.Draft)]
    public void ParseStatus_accepts_python_aliases(string value, OfferStatus expected)
    {
        Assert.Equal(expected, OfferCommandSupport.ParseStatus(value).Value);
    }

    [Theory]
    [InlineData("PolicyAutoApproved", OfferApprovalStatus.AutoApproved)]
    [InlineData("auto_approved", OfferApprovalStatus.AutoApproved)]
    [InlineData("pending_manager", OfferApprovalStatus.PendingManager)]
    public void ParseApproval_accepts_python_aliases(string value, OfferApprovalStatus expected)
    {
        Assert.Equal(expected, OfferCommandSupport.ParseApproval(value).Value);
    }

    [Theory]
    [InlineData("Sku", "کالای تکی")]
    [InlineData("SingleItem", "کالای تکی")]
    [InlineData("volume_ladder", "پله حجمی")]
    [InlineData("basket", "معامله سبد")]
    [InlineData("credit", "آفر اعتباری")]
    [InlineData("CompletionBundle", "بسته تکمیل موجودی")]
    public void KindToPersian_uses_python_display_labels(string value, string expected)
    {
        Assert.Equal(expected, OfferLabels.KindToPersian(value));
    }

    [Theory]
    [InlineData("Active", "فعال")]
    [InlineData("draft", "پیش نویس")]
    [InlineData("Presented", "ارائه شده")]
    [InlineData("Applied", "اعمال شده در سبد")]
    public void StatusToPersian_uses_python_display_labels(string value, string expected)
    {
        Assert.Equal(expected, OfferLabels.StatusToPersian(value));
    }
}
