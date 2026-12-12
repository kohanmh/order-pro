using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Application.Otps;

internal static class EffectiveOtp
{
    public static async Task<OtpOptions> MergeAsync(
        OtpOptions baseline,
        IRuntimeSettingReader reader,
        CancellationToken cancellationToken)
    {
        return new OtpOptions
        {
            ExpireSeconds = await reader.GetAsync("OTP_EXPIRE_SECONDS", baseline.ExpireSeconds, cancellationToken),
            MaxAttempts = await reader.GetAsync("OTP_MAX_ATTEMPTS", baseline.MaxAttempts, cancellationToken),
            MaxAttemptsPerSource = await reader.GetAsync("OTP_MAX_ATTEMPTS_PER_SOURCE", baseline.MaxAttemptsPerSource, cancellationToken),
            RateLimitSeconds = await reader.GetAsync("OTP_RATE_LIMIT_SECONDS", baseline.RateLimitSeconds, cancellationToken),
            DailyLimit = await reader.GetAsync("OTP_DAILY_LIMIT", baseline.DailyLimit, cancellationToken),
            DailyIpLimit = await reader.GetAsync("OTP_DAILY_IP_LIMIT", baseline.DailyIpLimit, cancellationToken),
            NoChallengeAttemptsPerSource = await reader.GetAsync(
                "OTP_NO_CHALLENGE_ATTEMPTS_PER_SOURCE",
                baseline.NoChallengeAttemptsPerSource,
                cancellationToken),
            Length = await reader.GetAsync("OTP_LENGTH", baseline.Length, cancellationToken),
            SmsEnabled = await reader.GetAsync("SMS_ENABLED", baseline.SmsEnabled, cancellationToken),
            Pepper = baseline.Pepper,
            NotificationBaseUrl = baseline.NotificationBaseUrl,
            NotificationInternalApiKey = baseline.NotificationInternalApiKey,
            SmsRecipientMobiles = baseline.SmsRecipientMobiles,
            EnvironmentName = baseline.EnvironmentName
        };
    }
}
