using System.Security.Cryptography;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Otps;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

internal sealed class VerifyOtpCommandHandler(
    IOtpRepository otps,
    IUserRepository users,
    ISessionRepository sessions,
    ISessionCache sessionCache,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOtpSettings otpSettings,
    IRuntimeSettingReader runtimeSettings,
    IIdentityProviderService identityProvider,
    IEncryptionService encryptionService,
    IHashingService hashingService) : ICommandHandler<VerifyOtpCommand, VerifyOtpResponse>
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
        if (tokens.IsFailure)
        {
            return Result.Failure<VerifyOtpResponse>(tokens.Error);
        }

        UserLoginResponse login = tokens.Value;
        Result<(global::OrderPro.Modules.Identity.Domain.Sessions.Session Session, TimeSpan Ttl)> started =
            AuthSessionFactory.Start(
                user,
                login,
                request.ClientId,
                hashingService,
                now,
                ip,
                request.UserAgent);
        if (started.IsFailure)
        {
            return Result.Failure<VerifyOtpResponse>(started.Error);
        }

        sessions.Insert(started.Value.Session);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await AuthSessionFactory.TryCacheLoginAsync(
            sessionCache,
            started.Value.Session,
            user.SecurityStamp,
            started.Value.Ttl,
            cancellationToken);

        return new VerifyOtpResponse(false, user.Id, login);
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
