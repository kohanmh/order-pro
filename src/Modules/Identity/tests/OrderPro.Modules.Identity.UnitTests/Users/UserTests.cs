using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.UnitTests.Users;

public sealed class UserTests
{
    [Fact]
    public void Create_uses_identity_guid_as_user_id()
    {
        var identityId = Guid.Parse("3f1a2b4c-5d6e-7788-99aa-bbccddeeff00");
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);

        var user = User.Create("Ali", "Rezaei", "ali@example.com", "09123456789", identityId.ToString(), now);

        Assert.Equal(identityId, user.Id);
        Assert.Equal(identityId.ToString(), user.IdentityId);
        Assert.Equal("09123456789", user.Mobile);
        Assert.Equal("ali@example.com", user.Username);
    }

    [Fact]
    public void SetPasswordHash_stores_hash_and_updates_timestamp()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var user = User.Create("Ali", "Rezaei", "ali@example.com", "09123456789", Guid.NewGuid().ToString(), now);
        DateTime later = now.AddMinutes(5);

        user.SetPasswordHash("encrypted-password", later);

        Assert.Equal("encrypted-password", user.PasswordHash);
        Assert.Equal(later, user.UpdatedAt);
    }

    [Fact]
    public void Update_applies_profile_fields_and_skips_when_unchanged()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var user = User.Create("Ali", "Rezaei", "ali@example.com", "09123456789", Guid.NewGuid().ToString(), now);

        user.Update("Ali", "Rezaei", "ali@example.com", "ali@example.com", "09123456789", null, false, false, false, now);
        Assert.Equal(now, user.UpdatedAt);

        DateTime later = now.AddMinutes(1);
        user.Update("Sara", "Karimi", "sara", "sara@example.com", "09987654321", "buyer", true, true, false, later);

        Assert.Equal("Sara", user.FirstName);
        Assert.Equal("Karimi", user.LastName);
        Assert.True(user.IsApprover);
        Assert.Equal(later, user.UpdatedAt);
    }

    [Fact]
    public void SetStatus_updates_when_changed_and_is_idempotent()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var user = User.Create("Ali", "Rezaei", "ali@example.com", "09123456789", Guid.NewGuid().ToString(), now);
        user.Update("Ali", "Rezaei", "ali", "ali@example.com", "09123456789", null, false, false, false, now);

        DateTime later = now.AddMinutes(1);
        Assert.True(user.SetStatus(UserStatus.Active, later).IsSuccess);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(later, user.UpdatedAt);

        DateTime same = later.AddMinutes(1);
        Assert.True(user.SetStatus(UserStatus.Active, same).IsSuccess);
        Assert.Equal(later, user.UpdatedAt);

        DateTime suspendedAt = same.AddMinutes(1);
        Assert.True(user.SetStatus(UserStatus.Suspended, suspendedAt).IsSuccess);
        Assert.Equal(UserStatus.Suspended, user.Status);
        Assert.Equal(suspendedAt, user.UpdatedAt);
    }

    [Fact]
    public void AddRole_is_idempotent_and_remove_requires_existing_role()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var user = User.Create("Ali", "Rezaei", "ali@example.com", "09123456789", Guid.NewGuid().ToString(), now);
        Role role = Role.Create("buyer", ApplicationType.Admin, [], now).Value;

        Assert.True(user.AddRole(role).IsSuccess);
        Assert.True(user.AddRole(role).IsSuccess);
        Assert.Single(user.Roles);
        Assert.True(user.RemoveRole(99).IsFailure);
        Assert.True(user.RemoveRole(role.Id).IsSuccess);
        Assert.Empty(user.Roles);
    }
}
