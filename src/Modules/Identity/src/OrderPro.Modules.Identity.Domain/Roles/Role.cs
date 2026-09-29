using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Domain.Roles;

public sealed class Role
{
    private Role() { }
    private Role(string name)
    {
        Name = name;
        IsActive = true;
    }
    public int Id { get; private set; }
    public string Name { get; private set; }
    public ApplicationType Application { get; private set; }
    public bool IsActive { get; private set; }

    public ICollection<User> Users { get; init; } = [];
    public ICollection<Permission> Permissions { get; init; } = [];

    public static Result<Role> Create(string name, ICollection<Permission> permissions)
    {
        return new Role(name)
        {
            Permissions = permissions
        };
    }
}
