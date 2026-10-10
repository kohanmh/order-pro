using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Domain.Roles;

public sealed class Role
{
    private Role() { }
    private Role(string name, ApplicationType application, ICollection<Permission> permissions, DateTime CreatedAt)
    {
        Name = name;
        Application = application;
        Permissions = permissions;
        IsSystemic = false;
        IsActive = true;
        CreatedAtUtc = CreatedAt;
        UpdatedAtUtc = CreatedAt;
    }
    public int Id { get; private set; }
    public string Name { get; private set; }
    public ApplicationType Application { get; private set; }
    public bool IsSystemic { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public ICollection<User> Users { get; init; } = [];
    public ICollection<Permission> Permissions { get; init; } = [];

    public static Result<Role> Create(
        string name,
        ApplicationType application,
        ICollection<Permission> permissions, DateTime createdAt)
    {
        if (!Enum.IsDefined(application))
        {
            return Result.Failure<Role>(RoleErrors.InvalidApplication);
        }

        return new Role(name, application, permissions, createdAt);
    }

    public Result Update(string name, IReadOnlyCollection<Permission> permissions, DateTime updatedAt)
    {
        Name = name;
        UpdatedAtUtc = updatedAt;
        ReplacePermissions(permissions);
        return Result.Success();
    }

    public Result Delete(bool hasAssignedUsers)
    {
        if (hasAssignedUsers)
        {
            return Result.Failure(RoleErrors.AssignedToUsers(Id));
        }

        return Result.Success();
    }

    private void ReplacePermissions(IReadOnlyCollection<Permission> permissions)
    {
        var removed = Permissions
            .Where(current => permissions.All(permission => permission.Id != current.Id))
            .ToList();

        foreach (Permission permission in removed)
        {
            Permissions.Remove(permission);
        }

        foreach (Permission permission in permissions)
        {
            if (Permissions.All(current => current.Id != permission.Id))
            {
                Permissions.Add(permission);
            }
        }
    }
}
