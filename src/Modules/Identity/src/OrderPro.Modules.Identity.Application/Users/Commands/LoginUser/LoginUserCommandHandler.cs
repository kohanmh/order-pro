using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Sessions;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

internal sealed class LoginUserCommandHandler(
    IUserRepository userRepository,
    IIdentityProviderService identityProviderService,
    ISessionRepository sessions,
    ISessionCache sessionCache,
    IHashingService hashingService,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<LoginUserCommand, UserLoginResponse>
{
    public async Task<Result<UserLoginResponse>> Handle(
        LoginUserCommand request,
        CancellationToken cancellationToken)
    {
        string cleanUsername = request.Username.Trim();

        User? user = await userRepository.GetByUsernameAsync(cleanUsername, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserLoginResponse>(UserErrors.InvalidCredentials);
        }

        if (user.Status != UserStatus.Active)
        {
            return Result.Failure<UserLoginResponse>(UserErrors.AccountNotActive);
        }

        Result<UserLoginResponse> tokens = await identityProviderService.LoginUserAsync(
            request.ClientId,
            cleanUsername,
            request.Password,
            cancellationToken);
        if (tokens.IsFailure)
        {
            return tokens;
        }

        DateTime now = clock.UtcNow;
        Result<(global::OrderPro.Modules.Identity.Domain.Sessions.Session Session, TimeSpan Ttl)> started =
            AuthSessionFactory.Start(
                user,
                tokens.Value,
                request.ClientId,
                hashingService,
                now,
                request.IpAddress,
                request.UserAgent);
        if (started.IsFailure)
        {
            return Result.Failure<UserLoginResponse>(started.Error);
        }

        sessions.Insert(started.Value.Session);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await AuthSessionFactory.TryCacheLoginAsync(
            sessionCache,
            started.Value.Session,
            user.SecurityStamp,
            started.Value.Ttl,
            cancellationToken);

        return tokens.Value;
    }
}
