using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Roles;
using System.Reflection;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.UnitTests.Roles;

public sealed class RoleTests
{
    private static readonly DateTime Now = new(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_assigns_one_application()
    {
        Result<Role> result = Role.Create("Manager", ApplicationType.Admin, [], Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationType.Admin, result.Value.Application);
        Assert.Equal(Now, result.Value.CreatedAtUtc);
    }

    [Fact]
    public void Create_fails_when_application_is_not_defined()
    {
        Result<Role> result = Role.Create("Manager", (ApplicationType)999, [], Now);

        Assert.True(result.IsFailure);
        Assert.Equal(RoleErrors.InvalidApplication.Code, result.Error.Code);
    }

    [Fact]
    public void Create_accepts_all_applications()
    {
        Result<Role> result = Role.Create("Manager", ApplicationType.All, [], Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationType.All, result.Value.Application);
    }

    [Fact]
    public void Update_replaces_name_and_permissions()
    {
        Permission current = PermissionWith(1, "orders.read");
        Permission kept = PermissionWith(2, "orders.write");
        Permission added = PermissionWith(3, "users.read");
        Role role = Role.Create("Manager", ApplicationType.Admin, [current, kept], Now).Value;
        DateTime later = Now.AddHours(1);

        Result result = role.Update("Supervisor", [kept, added], later);

        Assert.True(result.IsSuccess);
        Assert.Equal("Supervisor", role.Name);
        Assert.Equal(later, role.UpdatedAtUtc);
        Assert.Equal([2, 3], role.Permissions.Select(permission => permission.Id).Order().ToArray());
    }

    [Fact]
    public void Delete_fails_when_users_are_assigned()
    {
        Role role = Role.Create("Manager", ApplicationType.Admin, [], Now).Value;

        Result result = role.Delete(hasAssignedUsers: true);

        Assert.True(result.IsFailure);
        Assert.Equal(RoleErrors.AssignedToUsers(role.Id).Code, result.Error.Code);
    }

    [Fact]
    public void Delete_succeeds_when_no_users_are_assigned()
    {
        Role role = Role.Create("Manager", ApplicationType.Admin, [], Now).Value;

        Result result = role.Delete(hasAssignedUsers: false);

        Assert.True(result.IsSuccess);
    }

    private static Permission PermissionWith(int id, string name)
    {
        var permission = new Permission();
        typeof(Entity<int>).GetProperty(nameof(Permission.Id), BindingFlags.Instance | BindingFlags.Public)!.SetValue(permission, id);
        typeof(Permission).GetProperty(nameof(Permission.Name), BindingFlags.Instance | BindingFlags.Public)!.SetValue(permission, name);
        return permission;
    }
}
