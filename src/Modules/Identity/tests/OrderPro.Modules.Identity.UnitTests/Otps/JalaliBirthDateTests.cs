using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.UnitTests.Otps;

public sealed class JalaliBirthDateTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("1354/06/21", "1354/06/21")]
    [InlineData("۱۳۵۴/۶/۲۱", "1354/06/21")]
    [InlineData("1354-6-21", "1354/06/21")]
    public void Normalize_accepts_supported_jalali_shapes(string input, string expected)
    {
        Result<string> result = JalaliBirthDate.Normalize(input, Now);
        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2020/01/01")]
    [InlineData("1500/01/01")]
    [InlineData("1354/13/01")]
    public void Normalize_rejects_invalid_or_future_dates(string input)
    {
        Result<string> result = JalaliBirthDate.Normalize(input, Now);
        Assert.True(result.IsFailure);
        Assert.Equal("Registration.InvalidBirthDate", result.Error.Code);
    }
}
