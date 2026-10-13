using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Infrastructure.Settings;

internal sealed class EnvironmentRuntimeValues(
    IConfiguration configuration,
    IOptions<OtpOptions> otp) : IEnvironmentRuntimeValues
{
    public string? GetRaw(string key)
    {
        string? direct = configuration[key] ?? configuration[$"RuntimeSettings:{key}"];
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return direct;
        }

        OtpOptions options = otp.Value;
        return key switch
        {
            "OTP_EXPIRE_SECONDS" => options.ExpireSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_MAX_ATTEMPTS" => options.MaxAttempts.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_RATE_LIMIT_SECONDS" => options.RateLimitSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_DAILY_LIMIT" => options.DailyLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_LENGTH" => options.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_MAX_ATTEMPTS_PER_SOURCE" => options.MaxAttemptsPerSource.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_DAILY_IP_LIMIT" => options.DailyIpLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "OTP_NO_CHALLENGE_ATTEMPTS_PER_SOURCE" => options.NoChallengeAttemptsPerSource.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "SMS_ENABLED" => options.SmsEnabled ? "true" : "false",
            _ => null
        };
    }
}
