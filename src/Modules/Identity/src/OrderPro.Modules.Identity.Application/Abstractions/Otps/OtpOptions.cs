namespace OrderPro.Modules.Identity.Application.Abstractions.Otps;

public sealed class OtpOptions
{
    public const string SectionName = "Identity:Otp";

    public int ExpireSeconds { get; init; } = 120;

    public int MaxAttempts { get; init; } = 5;

    public int MaxAttemptsPerSource { get; init; } = 3;

    public int RateLimitSeconds { get; init; } = 60;

    public int DailyLimit { get; init; } = 20;

    public int DailyIpLimit { get; init; } = 100;

    public int NoChallengeAttemptsPerSource { get; init; } = 20;

    public int Length { get; init; } = 6;

    public bool SmsEnabled { get; init; }

    public string Pepper { get; init; } = string.Empty;

    public string NotificationBaseUrl { get; init; } = string.Empty;

    public string NotificationInternalApiKey { get; init; } = string.Empty;

    public string[] SmsRecipientMobiles { get; init; } = [];

    public string EnvironmentName { get; set; } = string.Empty;
}
