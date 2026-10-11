using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RefreshToken;

internal sealed class RefreshTokenCommandHandler(IIdentityProviderService identityProviderService) : ICommandHandler<RefreshTokenCommand, UserLoginResponse>
{
    public async Task<Result<UserLoginResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        Result<UserLoginResponse> result = await identityProviderService.RefreshTokenAsync(request.ClientId, request.RefreshToken, cancellationToken);

        return result;
    }
}