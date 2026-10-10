using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

internal sealed class CreateRoleCommandHandler(
    IRoleRepository roleRepository,
    IPermissionRepository permissionRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateRoleCommand, int>
{
    public async Task<Result<int>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        bool isNameUnique = await roleRepository.IsNameUniqueAsync(0, request.Name, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<int>(RoleErrors.NameAlreadyExists(request.Name));
        }

        List<Permission> permissions = await permissionRepository.GetByIdsAsync(request.PermissionIds, cancellationToken);

        if (permissions.Count != request.PermissionIds.Count)
        {
            var missingIds = request.PermissionIds.Except(permissions.Select(p => p.Id)).ToList();
            return Result.Failure<int>(RoleErrors.PermissionsNotFound(missingIds));
        }

        Result<Role> roleResult = Role.Create(request.Name, request.Application, permissions, dateTimeProvider.UtcNow);

        if (roleResult.IsFailure)
        {
            return Result.Failure<int>(roleResult.Error);
        }

        roleRepository.Insert(roleResult.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return roleResult.Value.Id;
    }
}