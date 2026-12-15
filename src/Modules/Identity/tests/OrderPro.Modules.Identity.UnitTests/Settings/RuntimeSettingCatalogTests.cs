using OrderPro.Modules.Identity.Application.Settings;

namespace OrderPro.Modules.Identity.UnitTests.Settings;

public sealed class RuntimeSettingCatalogTests
{
    [Fact]
    public void Allowlist_excludes_credentials_and_boot_time_keys()
    {
        Assert.All(RuntimeSettingCatalog.All, item =>
        {
            Assert.False(RuntimeSettingCatalog.IsCredential(item.Key));
            Assert.False(RuntimeSettingCatalog.IsBootOnly(item.Key));
        });
        Assert.True(RuntimeSettingCatalog.IsCredential("SERVICE_API_KEY"));
        Assert.True(RuntimeSettingCatalog.IsBootOnly("REDIS_URL"));
        Assert.False(RuntimeSettingCatalog.IsCredential("LLM_MAX_OUTPUT_TOKENS"));
    }

    [Theory]
    [InlineData("ORDER_DECREMENT_STOCK", "بله", "true")]
    [InlineData("ORDER_DECREMENT_STOCK", "0", "false")]
    [InlineData("OTP_EXPIRE_SECONDS", "30", "30")]
    [InlineData("SMS_PROVIDER", " provider-from-notification ", "provider-from-notification")]
    public void TryNormalize_matches_django_parse(string key, string raw, string expected)
    {
        Assert.True(RuntimeSettingCatalog.TryNormalize(key, raw, out string normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void TryNormalize_rejects_unknown_and_below_minimum()
    {
        Assert.False(RuntimeSettingCatalog.TryNormalize("NOT_A_KEY", "1", out _));
        Assert.False(RuntimeSettingCatalog.TryNormalize("OTP_EXPIRE_SECONDS", "0", out _));
        Assert.Contains(RuntimeSettingCatalog.All, item => item.Key == "ORDER_DECREMENT_STOCK");
        Assert.Contains(RuntimeSettingCatalog.All, item => item.Key == "DEVICE_MAX_ACTIVE");
        Assert.Contains(RuntimeSettingCatalog.All, item => item.Key == "SHAHKAR_PROVIDER");
        Assert.Contains(RuntimeSettingCatalog.All, item => item.Key == "IDENTITY_INQUIRY_PROVIDER");
        Assert.False(RuntimeSettingCatalog.TryNormalize("DEVICE_MAX_ACTIVE", "0", out _));
        Assert.True(RuntimeSettingCatalog.TryNormalize("DEVICE_MAX_ACTIVE", "5", out string devices));
        Assert.Equal("5", devices);
        Assert.True(RuntimeSettingCatalog.TryNormalize("SHAHKAR_PROVIDER", "finnotech", out string shahkar));
        Assert.Equal("finnotech", shahkar);
    }

    [Fact]
    public void Sms_provider_is_stored_as_generic_text_without_a_provider_allowlist()
    {
        const string value = "future-provider-owned-by-notification";
        Assert.True(RuntimeSettingCatalog.TryNormalize("SMS_PROVIDER", value, out string normalized));
        Assert.Equal(value, normalized);
    }
}
