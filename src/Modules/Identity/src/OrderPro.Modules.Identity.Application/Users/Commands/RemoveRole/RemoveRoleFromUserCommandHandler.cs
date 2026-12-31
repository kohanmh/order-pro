using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RemoveRole;

internal sealed class RemoveRoleFromUserCommandHandler(
    IUserCommandRepository userRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveRoleFromUserCommand>
{
    public async Task<Result> Handle(RemoveRoleFromUserCommand request, CancellationToken cancellationToken)
    {
        User user = await userRepository.GetByIdWithRolesAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }
        Result result = user.RemoveRole(request.RoleId);
        if (result.IsFailure)
        {
            return result;
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}