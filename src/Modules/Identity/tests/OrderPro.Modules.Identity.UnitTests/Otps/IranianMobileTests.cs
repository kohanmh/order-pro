using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.UnitTests.Otps;

public sealed class IranianMobileTests
{
    [Fact]
    public void Normalize_accepts_local_and_international_forms()
    {
        Assert.Equal("09123456789", IranianMobile.Normalize("09123456789").Value);
        Assert.Equal("09123456789", IranianMobile.Normalize("+989123456789").Value);
        Assert.Equal("09123456789", IranianMobile.Normalize("00989123456789").Value);
        Assert.Equal("09123456789", IranianMobile.Normalize("989123456789").Value);
        Assert.Equal("09123456789", IranianMobile.Normalize("0912 345-6789").Value);
        Assert.Equal("09123456789", IranianMobile.Normalize("۰۹۱۲۳۴۵۶۷۸۹").Value);
    }

    [Fact]
    public void Normalize_rejects_invalid_numbers()
    {
        Assert.True(IranianMobile.Normalize(null).IsFailure);
        Assert.True(IranianMobile.Normalize("08123456789").IsFailure);
        Assert.True(IranianMobile.Normalize("0912345678").IsFailure);
        Assert.Equal(OtpErrors.MobileInvalid, IranianMobile.Normalize("not-a-phone").Error);
    }
}
