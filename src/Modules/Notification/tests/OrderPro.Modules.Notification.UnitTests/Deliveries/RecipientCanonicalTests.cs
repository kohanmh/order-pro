using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.UnitTests.Deliveries;

public sealed class RecipientCanonicalTests
{
    [Fact]
    public void Mobile_normalizes_country_and_persian_digits()
    {
        Assert.Equal("09123456789", RecipientCanonical.Mobile("+98 912 345 6789").Value);
        Assert.Equal("09123456789", RecipientCanonical.Mobile("۰۹۱۲۳۴۵۶۷۸۹").Value);
        Assert.Equal("09123456789", RecipientCanonical.Mobile("00989123456789").Value);
    }

    [Fact]
    public void Email_is_lower_trimmed()
    {
        Assert.Equal("user@example.com", RecipientCanonical.Email(" User@Example.COM ").Value);
        Assert.True(RecipientCanonical.Email("not-an-email").IsFailure);
    }

    [Fact]
    public void Delivery_key_stays_within_column_length()
    {
        string key = DeliveryKeys.ForRecipient(new string('a', 160), "09123456789");
        Assert.True(key.Length <= DeliveryKeys.MaxLength);
        Assert.Equal(key, DeliveryKeys.ForRecipient(new string('a', 160), "09123456789"));
    }
}
