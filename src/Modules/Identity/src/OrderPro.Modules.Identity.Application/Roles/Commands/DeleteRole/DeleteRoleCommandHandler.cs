using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.DeleteRole;

internal sealed class DeleteRoleCommandHandler(
    IRoleCommandRepository roleRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteRoleCommand>
{
    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        Role? role = await roleRepository.GetByIdAsync(request.Id, cancellationToken);
        if (role is null)
        {
            return Result.Failure(RoleErrors.NotFound(request.Id));
        }

        bool hasAssignedUsers = await roleRepository.HasAssignedUsersAsync(role.Id, cancellationToken);
        Result deleteResult = role.Delete(hasAssignedUsers);
        if (deleteResult.IsFailure)
        {
            return deleteResult;
        }

        roleRepository.Delete(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
