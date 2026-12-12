using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;

internal sealed class RequestOtpCommandHandler(
    IOtpRepository otps,
    IUserRepository users,
    IOtpSmsSender sms,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOtpSettings otpSettings,
    IRuntimeSettingReader runtimeSettings) : ICommandHandler<RequestOtpCommand, RequestOtpResponse>
{
    public async Task<Result<RequestOtpResponse>> Handle(RequestOtpCommand request, CancellationToken cancellationToken)
    {
        Result<string> mobile = IranianMobile.Normalize(request.Mobile);
        if (mobile.IsFailure)
        {
            return Result.Failure<RequestOtpResponse>(mobile.Error);
        }

        User? user = await users.GetByMobileAsync(mobile.Value, cancellationToken);
        if (user is null)
        {
            return Result.Failure<RequestOtpResponse>(UserErrors.NotFoundByMobile);
        }
        if (user.Status != UserStatus.Active)
        {
            return Result.Failure<RequestOtpResponse>(UserErrors.AccountNotActive);
        }

        OtpOptions settings = await EffectiveOtp.MergeAsync(otpSettings.Current, runtimeSettings, cancellationToken);
        DateTime now = clock.UtcNow;
        DateTime windowStart = now.AddSeconds(-Math.Max(1, settings.RateLimitSeconds));
        string ip = request.IpAddress ?? string.Empty;

        if (await otps.CountSendsSinceAsync(mobile.Value, null, windowStart, cancellationToken) > 0)
        {
            return Result.Failure<RequestOtpResponse>(
                Error.Problem("Otp.MobileRateLimited", $"لطفاً {settings.RateLimitSeconds} ثانیه صبر کنید"));
        }

        DateTime dayStart = IranDay.StartUtc(now);
        if (await otps.CountSendsSinceAsync(null, ip, dayStart, cancellationToken) >= settings.DailyIpLimit)
        {
            return Result.Failure<RequestOtpResponse>(OtpErrors.DailyIpLimited);
        }

        if (await otps.CountSendsSinceAsync(mobile.Value, null, dayStart, cancellationToken) >= settings.DailyLimit)
        {
            return Result.Failure<RequestOtpResponse>(OtpErrors.DailyLimited);
        }

        if (!settings.SmsEnabled || string.IsNullOrWhiteSpace(settings.Pepper))
        {
            return Result.Failure<RequestOtpResponse>(OtpErrors.SmsUnavailable);
        }

        await otps.InvalidateOpenAsync(mobile.Value, cancellationToken);
        RequestOtpResponse accepted = new(
            "کد تأیید ارسال شد",
            settings.ExpireSeconds,
            settings.Length);

        string code = OtpCodeGenerator.Create(settings.Length);
        var issued = OtpCode.Issue(
            mobile.Value,
            OtpCodeHasher.Hash(settings.Pepper, code),
            now,
            now.AddSeconds(Math.Max(1, settings.ExpireSeconds)));
        otps.Insert(issued);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        string[] smsRecipients = IsDevelopmentOrStage(settings.EnvironmentName)
            ? settings.SmsRecipientMobiles
            .Where(recipient => !string.IsNullOrWhiteSpace(recipient))
            .Select(recipient => recipient.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray()
            : [];
        Result sent = await sms.SendAsync(
            smsRecipients.Length == 0 ? [mobile.Value] : smsRecipients,
            code,
            $"otp:{issued.Id:N}",
            cancellationToken);
        if (sent.IsFailure)
        {
            await otps.ConsumeAsync(issued.Id, issued.CodeHash, now, cancellationToken);
            return Result.Failure<RequestOtpResponse>(OtpErrors.SmsUnavailable);
        }

        otps.InsertSend(OtpSend.Record(mobile.Value, ip, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return accepted;
    }

    private static bool IsDevelopmentOrStage(string environmentName) =>
        environmentName.Contains("develop", StringComparison.OrdinalIgnoreCase)
        || environmentName.Contains("stage", StringComparison.OrdinalIgnoreCase);
}

internal static class IranDay
{
    private static readonly TimeZoneInfo Zone = Resolve();

    public static DateTime StartUtc(DateTime utcNow)
    {
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), Zone);
        var start = DateTime.SpecifyKind(local.Date, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(start, Zone);
    }

    private static TimeZoneInfo Resolve()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
