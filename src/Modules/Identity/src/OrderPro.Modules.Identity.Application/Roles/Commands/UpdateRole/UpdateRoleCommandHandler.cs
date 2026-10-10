using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.UpdateRole;

internal sealed class UpdateRoleCommandHandler(
    IRoleRepository roleRepository,
    IPermissionRepository permissionRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateRoleCommand>
{
    public async Task<Result> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        Role? role = await roleRepository.GetWithPermissionsAsync(request.Id, cancellationToken);
        if (role is null)
        {
            return Result.Failure(RoleErrors.NotFound(request.Id));
        }

        bool isNameUnique = await roleRepository.IsNameUniqueAsync(role.Id, request.Name, cancellationToken);

        if (!isNameUnique)
        {
            return Result.Failure(RoleErrors.NameAlreadyExists(request.Name));
        }

        var permissionIds = request.PermissionIds.Distinct().ToList();

        List<Permission> permissions = await permissionRepository.GetByIdsAsync(permissionIds, cancellationToken);

        if (permissions.Count != permissionIds.Count)
        {
            var missingIds = permissionIds.Except(permissions.Select(permission => permission.Id)).ToList();

            return Result.Failure(RoleErrors.PermissionsNotFound(missingIds));
        }

        Result updateResult = role.Update(request.Name, permissions, dateTimeProvider.UtcNow);

        if (updateResult.IsFailure)
        {
            return updateResult;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
