using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

internal sealed class LoginUserCommandHandler(IIdentityProviderService identityProviderService)
    : ICommandHandler<LoginUserCommand, UserLoginResponse>
{
    public async Task<Result<UserLoginResponse>> Handle(
        LoginUserCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Result.Failure<UserLoginResponse>(UserErrors.InvalidCredentials);
        }

        string cleanUsername = request.Username.Trim();

        Result<UserLoginResponse> result = await identityProviderService.LoginUserAsync(
            cleanUsername,
            request.Password,
            cancellationToken);

        return result;
    }
}