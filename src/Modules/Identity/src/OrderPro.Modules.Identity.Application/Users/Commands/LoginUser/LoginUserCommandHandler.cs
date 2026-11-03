using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

internal sealed class LoginUserCommandHandler(
    IUserRepository userRepository,
    IIdentityProviderService identityProviderService)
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

        Result<UserLoginResponse> result = await identityProviderService.LoginUserAsync(
            request.ClientId,
            cleanUsername,
            request.Password,
            cancellationToken);

        return result;
    }
}
