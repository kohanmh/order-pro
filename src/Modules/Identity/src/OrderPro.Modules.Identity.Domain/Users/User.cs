using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users.Events;

namespace OrderPro.Modules.Identity.Domain.Users;

public sealed class User : Entity
{
    private User() { }
    private readonly List<Role> _roles = [];

    public Guid Id { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string Username { get; private set; }
    public string? Email { get; private set; }
    public string Mobile { get; private set; }
    public string? Position { get; private set; }
    public bool EmailVerified { get; private set; }
    public bool MobileVerified { get; private set; }
    public UserStatus Status { get; private set; }
    public string IdentityId { get; private set; }
    public byte[] RowVersion { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyCollection<Role> Roles => _roles.AsReadOnly();

    public static User Create(string firstName, string lastName, string email, string mobile, string identityId, DateTime now)
    {
        Guid identityGuid = !string.IsNullOrEmpty(identityId) ? Guid.Parse(identityId) : Guid.NewGuid();
        var user = new User()
        {
            Id = identityGuid,
            FirstName = firstName,
            LastName = lastName,
            Username = email,
            Email = email,
            Mobile = mobile,
            IdentityId = identityId,
            CreatedAt = now,
            UpdatedAt = now
        };

        user.Raise(new UserRegisteredDomainEvent(user.Id));

        return user;
    }
    public void Update(string firstName, string lastName)
    {
        if (FirstName == firstName && LastName == lastName)
        {
            return;
        }

        FirstName = firstName;
        LastName = lastName;

        Raise(new UserProfileUpdatedDomainEvent(Id, FirstName, LastName));
    }
    public Result AddRole(Role role)
    {
        if (role is null)
        {
            return Result.Failure(UserErrors.RoleIsRequired);
        }
        if (_roles.Any(r => r.Id == role.Id))
        {
            return Result.Success();
        }

        _roles.Add(role);
        return Result.Success();
    }

    public Result RemoveRole(int roleId)
    {
        Role role = _roles.FirstOrDefault(r => r.Id == roleId);
        if (role is null)
        {
            return Result.Failure(UserErrors.RoleNotFound(roleId));
        }
        _roles.Remove(role);
        return Result.Success();
    }
}
