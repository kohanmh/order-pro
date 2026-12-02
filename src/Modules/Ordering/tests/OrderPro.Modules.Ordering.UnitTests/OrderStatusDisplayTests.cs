using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class OrderStatusDisplayTests
{
    [Theory]
    [InlineData(OrderStatus.Draft, "Draft", "پیش نویس")]
    [InlineData(OrderStatus.Pending, "Pending", "در انتظار")]
    [InlineData(OrderStatus.Approved, "Approved", "تایید شده")]
    [InlineData(OrderStatus.Processing, "Processing", "در حال پردازش")]
    [InlineData(OrderStatus.PartiallyShipped, "PartiallyShipped", "ارسال جزئی")]
    [InlineData(OrderStatus.Shipped, "Shipped", "ارسال شده")]
    [InlineData(OrderStatus.PartiallyDelivered, "PartiallyDelivered", "تحویل جزئی")]
    [InlineData(OrderStatus.Delivered, "Delivered", "تحویل شده")]
    [InlineData(OrderStatus.Cancelled, "Cancelled", "لغو شده")]
    [InlineData(OrderStatus.Rejected, "Rejected", "رد شده")]
    public void Status_has_english_wire_name_and_persian_display_label(
        OrderStatus status,
        string expectedEnglish,
        string expectedPersian)
    {
        Assert.Equal(expectedEnglish, OrderStatusDisplay.ToEn(status));
        Assert.Equal(expectedEnglish, OrderStatusDisplay.ToEn((int)status));
        Assert.Equal(expectedPersian, OrderStatusDisplay.ToFa(status));
        Assert.Equal(expectedPersian, OrderStatusDisplay.ToFa((int)status));
    }

    [Fact]
    public void Unknown_status_falls_back_to_numeric_text()
    {
        Assert.Equal("42", OrderStatusDisplay.ToEn(42));
        Assert.Equal("42", OrderStatusDisplay.ToFa(42));
    }
}
