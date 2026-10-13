using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LogoutUser;

internal sealed class LogoutUserCommandHandler(IIdentityProviderService identityProviderService)
    : ICommandHandler<LogoutUserCommand>
{
    public async Task<Result> Handle(LogoutUserCommand request, CancellationToken cancellationToken)
    {
        return await identityProviderService.LogoutUserAsync(
            request.ClientId,
            request.RefreshToken,
            request.AccessToken,
            cancellationToken);
    }
}
