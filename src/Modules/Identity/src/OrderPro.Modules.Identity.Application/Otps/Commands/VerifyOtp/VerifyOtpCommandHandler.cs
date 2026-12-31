using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using System.Security.Cryptography;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

internal sealed class VerifyOtpCommandHandler(
    IOtpCommandRepository otps,
    IUserCommandRepository users,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOtpSettings otpSettings,
    IRuntimeSettingReader runtimeSettings,
    IIdentityProviderService identityProvider,
    IEncryptionService encryptionService,
    IHashingService hashingService,
    IRoleCommandRepository roles,
    ICustomerDirectoryApi customers) : ICommandHandler<VerifyOtpCommand, VerifyOtpResponse>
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
        bool registration = request.Purpose == OtpPurpose.CustomerRegistration;
        User? pendingUser = null;
        string? registrationProof = null;
        string? nationalCode = null;
        if (registration)
        {
            if (request.ClientId != "customer" || string.IsNullOrWhiteSpace(request.RegistrationNationalCode))
            {
                return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
            }

            nationalCode = IranianMobile.TranslateDigits(request.RegistrationNationalCode).Trim();
            if (nationalCode.Length != 10 || nationalCode.Any(character => !char.IsAsciiDigit(character)))
            {
                return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
            }

            pendingUser = await users.GetByMobileAsync(mobile.Value, cancellationToken);
            registrationProof = OtpCodeHasher.Hash(settings.Pepper, $"customer-registration:{mobile.Value}:{nationalCode}");
            if (pendingUser is null || !pendingUser.CanConfirmCustomerMobile(now)
                || !string.Equals(pendingUser.RegistrationProof, registrationProof, StringComparison.Ordinal))
            {
                return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
            }
        }

        OtpCode? current = registration
            ? await otps.GetCurrentRegistrationAsync(mobile.Value, now, cancellationToken)
            : await otps.GetCurrentAsync(mobile.Value, now, cancellationToken);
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

        string codeHash = OtpCodeHasher.Hash(settings.Pepper, code);
        User? user;
        if (registration)
        {
            user = pendingUser!;
            Role? role = await roles.GetByIdAsync(RoleIds.Customer, cancellationToken);
            if (role is null)
            {
                return Result.Failure<VerifyOtpResponse>(OtpErrors.NotAllowed);
            }

            Result confirmed = await unitOfWork.ExecuteRegistrationAsync(async ct =>
            {
                int consumed = await otps.ConsumeAsync(current.Id, codeHash, now, ct);
                if (consumed != 1)
                {
                    return Result.Failure(OtpErrors.CodeInvalid);
                }

                Result activated = user.ConfirmCustomerMobile(mobile.Value, nationalCode!, registrationProof!, role, now);
                return activated.IsFailure
                    ? activated
                    : await identityProvider.EnableRegisteredCustomerAsync(user.Id, ct);
            }, cancellationToken);
            if (confirmed.IsFailure)
            {
                return Result.Failure<VerifyOtpResponse>(confirmed.Error);
            }

            Result provisioned = await customers.EnsureRegisteredCustomerAsync(
                user.Id,
                user.FirstName,
                user.LastName,
                mobile.Value,
                nationalCode!,
                cancellationToken);
            if (provisioned.IsFailure)
            {
                return Result.Failure<VerifyOtpResponse>(provisioned.Error);
            }
        }
        else
        {
            int consumed = await otps.ConsumeAsync(current.Id, codeHash, now, cancellationToken);
            if (consumed != 1)
            {
                return Result.Failure<VerifyOtpResponse>(OtpErrors.CodeInvalid);
            }

            user = await users.GetByMobileAsync(mobile.Value, cancellationToken);
            if (user is null)
            {
                return Result.Failure<VerifyOtpResponse>(UserErrors.NotFoundByMobile);
            }
            if (user.Status != UserStatus.Active)
            {
                return Result.Failure<VerifyOtpResponse>(UserErrors.AccountNotActive);
            }
        }

        bool useUsername = string.IsNullOrWhiteSpace(user.Email)
            || user.MobileVerified && (user.Username == user.Mobile
                || user.Username?.StartsWith(User.RegistrationUsernamePrefix, StringComparison.Ordinal) == true);
        string? username = useUsername ? user.Username : user.Email;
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

        sessions.Add(started.Value.Session);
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
