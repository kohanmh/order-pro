
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
namespace OrderPro.Modules.Identity.UnitTests.Settings;

public sealed class RuntimeSettingTests
{
    [Fact]
    public void Create_requires_non_empty_key()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(RuntimeSetting.Create(" ", "SMS", "value", Guid.NewGuid(), autoload: false, now).IsFailure);
        Assert.True(RuntimeSetting.Create(new string('k', 101), "SMS", "value", null, autoload: false, now).IsFailure);
    }

    [Fact]
    public void Replace_updates_value_and_actor()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        RuntimeSetting setting = RuntimeSetting.Create("sms.enabled", "SMS", "false", null, autoload: false, now).Value;
        var actor = Guid.NewGuid();
        DateTime later = now.AddHours(1);

        setting.Replace(" true ", actor, later);

        Assert.Equal("true", setting.Value);
        Assert.Equal(actor, setting.UpdatedBy);
        Assert.Equal(later, setting.UpdatedAtUtc);
    }
}
