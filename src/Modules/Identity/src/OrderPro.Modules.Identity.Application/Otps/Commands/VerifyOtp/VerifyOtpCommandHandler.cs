using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using System.Security.Cryptography;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Otps;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

internal sealed class VerifyOtpCommandHandler(
    IOtpRepository otps,
    IUserRepository users,
    IDeviceRepository devices,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOtpSettings otpSettings,
    IRuntimeSettingReader runtimeSettings,
    IIdentityProviderService identityProvider,
    IEncryptionService encryptionService) : ICommandHandler<VerifyOtpCommand, VerifyOtpResponse>
{
    public async Task<Result<VerifyOtpResponse>> Handle(VerifyOtpCommand request, CancellationToken cancellationToken)
    {
        Result<string> mobile = IranianMobile.Normalize(request.Mobile);
        if (mobile.IsFailure)
        {
            return Result.Failure<VerifyOtpResponse>(mobile.Error);
        }

        OtpOptions settings = await EffectiveOtp.MergeAsync(otpSettings.Current, runtimeSettings, cancellationToken);
        string code = (request.Code ?? string.Empty).Trim();
        if (code.Length != settings.Length || !IsDigits(code))
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.CodeInvalid);
        }

        if (string.IsNullOrWhiteSpace(settings.Pepper))
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.SmsUnavailable);
        }

        DateTime now = clock.UtcNow;
        string ip = request.IpAddress ?? string.Empty;
        OtpCode? current = await otps.GetCurrentAsync(mobile.Value, now, cancellationToken);
        if (current is null)
        {
            otps.InsertAttempt(OtpVerifyAttempt.Record(null, ip, false, now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            int misses = await otps.CountAttemptsAsync(
                null,
                ip,
                false,
                now.AddSeconds(-Math.Max(1, settings.RateLimitSeconds)),
                cancellationToken);
            return Result.Failure<VerifyOtpResponse>(
                misses > settings.NoChallengeAttemptsPerSource ? OtpErrors.VerifyRateLimited : OtpErrors.CodeInvalid);
        }

        otps.InsertAttempt(OtpVerifyAttempt.Record(current.Id, ip, true, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        int sourceAttempts = await otps.CountAttemptsAsync(current.Id, ip, true, null, cancellationToken);
        int globalAttempts = await otps.CountAttemptsAsync(current.Id, null, true, null, cancellationToken);
        if (sourceAttempts > settings.MaxAttemptsPerSource || globalAttempts > settings.MaxAttempts)
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.VerifyRateLimited);
        }

        int consumed = await otps.ConsumeAsync(current.Id, OtpCodeHasher.Hash(settings.Pepper, code), now, cancellationToken);
        if (consumed != 1)
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.CodeInvalid);
        }

        User? user = await users.GetByMobileAsync(mobile.Value, cancellationToken);
        if (user is null)
        {
            return Result.Failure<VerifyOtpResponse>(UserErrors.NotFoundByMobile);
        }
        if (user.Status != UserStatus.Active)
        {
            return Result.Failure<VerifyOtpResponse>(UserErrors.AccountNotActive);
        }

        // Same client installation → Touch only; never Insert another Devices row.
        string deviceKey = Device.NormalizeClientDeviceId(request.DeviceId.ToString("D"));
        Device? existing = await devices.GetByUserAndDeviceIdAsync(user.Id, deviceKey, cancellationToken);
        int maxActive = await EffectiveDeviceTrust.MaxActiveAsync(runtimeSettings, cancellationToken);
        bool pending;
        if (existing is null)
        {
            int approved = await devices.CountApprovedActiveAsync(user.Id, null, cancellationToken);
            Result<Device> created = Device.Register(
                user.Id,
                deviceKey,
                request.DeviceName,
                ip,
                request.UserAgent,
                approved,
                maxActive,
                now);
            if (created.IsFailure)
            {
                return Result.Failure<VerifyOtpResponse>(created.Error);
            }

            devices.Insert(created.Value);
            pending = !created.Value.IsApproved;
        }
        else
        {
            existing.Touch(request.DeviceName, ip, request.UserAgent, now);
            pending = !existing.IsApproved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (pending)
        {
            return new VerifyOtpResponse(true, user.Id, null);
        }

        string? username = string.IsNullOrWhiteSpace(user.Username) ? user.Email : user.Username;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
        }

        string password;
        try
        {
            password = encryptionService.Decrypt(user.PasswordHash);
        }
        catch (FormatException)
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
        }
        catch (CryptographicException)
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
        }
        catch (ArgumentException)
        {
            return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
        }

        Result<UserLoginResponse> tokens = await identityProvider.LoginUserAsync(
            request.ClientId,
            username.Trim(),
            password,
            cancellationToken);
        return tokens.IsFailure
            ? Result.Failure<VerifyOtpResponse>(tokens.Error)
            : new VerifyOtpResponse(false, user.Id, tokens.Value);
    }

    private static bool IsDigits(string code)
    {
        foreach (char character in code)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}
