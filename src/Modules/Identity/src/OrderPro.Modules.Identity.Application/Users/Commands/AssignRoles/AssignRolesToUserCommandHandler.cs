using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignRoles;

internal sealed class AssignRolesToUserCommandHandler(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignRolesToUserCommand>
{
    public async Task<Result> Handle(AssignRolesToUserCommand request, CancellationToken cancellationToken)
    {
        User user = await userRepository.GetByIdWithRolesAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }
        IReadOnlyList<Role> roles = await roleRepository.GetByIdsAsync(request.RoleIds, cancellationToken);

        if (roles.Count != request.RoleIds.Count)
        {
            var missingIds = request.RoleIds.Except(roles.Select(r => r.Id)).ToList();
            return Result.Failure(UserErrors.RolesNotFound(missingIds));
        }

        foreach (Role role in roles)
        {
            Result result = user.AddRole(role);
            if (result.IsFailure)
            {
                return result;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}