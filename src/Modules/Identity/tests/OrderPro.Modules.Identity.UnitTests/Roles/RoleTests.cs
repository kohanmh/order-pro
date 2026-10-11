using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.UnitTests.Roles;

public sealed class RoleTests
{
    [Fact]
    public void Create_assigns_one_application()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Result<Role> result = Role.Create("Manager", ApplicationType.Admin, [], now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationType.Admin, result.Value.Application);
    }

    [Fact]
    public void Create_fails_when_application_is_not_defined()
    {
        Result<Role> result = Role.Create(
            "Manager",
            (ApplicationType)0,
            [],
            new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc));

        Assert.True(result.IsFailure);
        Assert.Equal(RoleErrors.InvalidApplication.Code, result.Error.Code);
    }

    [Fact]
    public void Update_replaces_name_and_permissions()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Permission current = NewPermission(1, "orders.read");
        Permission kept = NewPermission(2, "orders.write");
        Permission added = NewPermission(3, "users.read");
        Role role = Role.Create("Manager", ApplicationType.Admin, [current, kept], now).Value;

        Result result = role.Update("Supervisor", [kept, added], now.AddMinutes(1));

        Assert.True(result.IsSuccess);
        Assert.Equal("Supervisor", role.Name);
        Assert.Equal([2, 3], role.Permissions.Select(permission => permission.Id).Order().ToArray());
    }

    [Fact]
    public void Delete_fails_when_users_are_assigned()
    {
        Role role = Role.Create(
            "Manager",
            ApplicationType.Admin,
            [],
            new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc)).Value;

        Result result = role.Delete(hasAssignedUsers: true);

        Assert.True(result.IsFailure);
        Assert.Equal(RoleErrors.AssignedToUsers(role.Id).Code, result.Error.Code);
    }

    [Fact]
    public void Delete_succeeds_when_no_users_are_assigned()
    {
        Role role = Role.Create(
            "Manager",
            ApplicationType.Admin,
            [],
            new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc)).Value;

        Result result = role.Delete(hasAssignedUsers: false);

        Assert.True(result.IsSuccess);
    }

    private static Permission NewPermission(int id, string name)
    {
        var permission = new Permission();
        typeof(Permission).GetProperty(nameof(Permission.Id))!.SetValue(permission, id);
        typeof(Permission).GetProperty(nameof(Permission.Name))!.SetValue(permission, name);
        return permission;
    }
}
