using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.UnitTests.Roles;

public sealed class RoleTests
{
    [Fact]
    public void Update_replaces_name_and_permissions()
    {
        var current = new Permission { Id = 1, Name = "orders.read" };
        var kept = new Permission { Id = 2, Name = "orders.write" };
        var added = new Permission { Id = 3, Name = "users.read" };
        Role role = Role.Create("Manager", [current, kept]).Value;

        Result result = role.Update("Supervisor", [kept, added]);

        Assert.True(result.IsSuccess);
        Assert.Equal("Supervisor", role.Name);
        Assert.Equal([2, 3], role.Permissions.Select(permission => permission.Id).Order().ToArray());
    }

    [Fact]
    public void Delete_fails_when_users_are_assigned()
    {
        Role role = Role.Create("Manager", []).Value;

        Result result = role.Delete(hasAssignedUsers: true);

        Assert.True(result.IsFailure);
        Assert.Equal(RoleErrors.AssignedToUsers(role.Id).Code, result.Error.Code);
    }

    [Fact]
    public void Delete_succeeds_when_no_users_are_assigned()
    {
        Role role = Role.Create("Manager", []).Value;

        Result result = role.Delete(hasAssignedUsers: false);

        Assert.True(result.IsSuccess);
    }
}
