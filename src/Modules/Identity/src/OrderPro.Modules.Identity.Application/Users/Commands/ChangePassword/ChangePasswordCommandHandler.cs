using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ChangePassword;

internal sealed class ChangePasswordCommandHandler(
    IUserCommandRepository userRepository,
    IIdentityProviderService identityProviderService,
    IEncryptionService encryptionService,
    ISessionCommandRepository sessions,
    ISessionCache sessionCache,
    IRevokedSessionStore revokedSessions,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        User? user = await userRepository.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        Result verified = await VerifyCurrentPasswordAsync(user, request, cancellationToken);
        if (verified.IsFailure)
        {
            return verified;
        }

        if (!string.IsNullOrWhiteSpace(user.IdentityId))
        {
            Result changed = await identityProviderService.ChangePasswordAsync(
                user.IdentityId,
                request.NewPassword,
                cancellationToken);
            if (changed.IsFailure)
            {
                return changed;
            }
        }

        DateTime now = dateTimeProvider.UtcNow;
        user.SetPasswordHash(encryptionService.Encrypt(request.NewPassword), now);

        IReadOnlyList<Domain.Sessions.Session> activeSessions =
            await sessions.ListActiveByUserAsync(user.Id, cancellationToken);
        UserSessionTerminator.RevokeAll(
            activeSessions,
            SessionRevocationReason.PasswordChanged,
            now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await UserSessionTerminator.PublishAsync(
            sessionCache,
            revokedSessions,
            user.Id,
            activeSessions,
            user.SecurityStamp,
            now,
            cancellationToken);

        return Result.Success();
    }

    private async Task<Result> VerifyCurrentPasswordAsync(
        User user,
        ChangePasswordCommand request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            try
            {
                string stored = encryptionService.Decrypt(user.PasswordHash);
                return PasswordsEqual(stored, request.CurrentPassword)
                    ? Result.Success()
                    : Result.Failure(IdentityProviderErrors.InvalidCredentials);
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
            {
                return Result.Failure(IdentityProviderErrors.InvalidCredentials);
            }
        }

        string? username = user.Email ?? user.Username ?? user.Mobile;
        if (string.IsNullOrWhiteSpace(request.ClientId) || string.IsNullOrWhiteSpace(username))
        {
            return Result.Failure(IdentityProviderErrors.InvalidCredentials);
        }

        Result<UserLoginResponse> login = await identityProviderService.LoginUserAsync(
            request.ClientId,
            username,
            request.CurrentPassword,
            cancellationToken);
        return login.IsFailure
            ? Result.Failure(IdentityProviderErrors.InvalidCredentials)
            : Result.Success();
    }

    private static bool PasswordsEqual(string stored, string provided)
    {
        byte[] storedBytes = Encoding.UTF8.GetBytes(stored);
        byte[] providedBytes = Encoding.UTF8.GetBytes(provided);
        return storedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(storedBytes, providedBytes);
    }
}
