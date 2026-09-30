using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.UnitTests.Otps;

public sealed class OtpCodeTests
{
    [Fact]
    public void Hasher_is_deterministic_for_same_pepper_and_code()
    {
        const string pepper = "orderpro-local-otp-pepper";
        string first = OtpCodeHasher.Hash(pepper, "123456");
        string second = OtpCodeHasher.Hash(pepper, "123456");

        Assert.Equal(first, second);
        Assert.NotEqual(first, OtpCodeHasher.Hash(pepper, "654321"));
        Assert.NotEqual(first, OtpCodeHasher.Hash("other-pepper", "123456"));
    }

    [Fact]
    public void Issue_records_unused_challenge()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var otp = OtpCode.Issue("09123456789", "abc", now, now.AddMinutes(2));

        Assert.Equal("09123456789", otp.Mobile);
        Assert.False(otp.IsUsed);
        Assert.Equal(now.AddMinutes(2), otp.ExpiresAtUtc);
    }

    [Fact]
    public void Generator_uses_requested_digit_count()
    {
        string four = OtpCodeGenerator.Create(4);
        string six = OtpCodeGenerator.Create(6);
        string fallback = OtpCodeGenerator.Create(2);

        Assert.Equal(4, four.Length);
        Assert.Equal(6, six.Length);
        Assert.Equal(6, fallback.Length);
    }
}
