using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users.Events;
namespace OrderPro.Modules.Identity.Domain.Users;

public sealed class User : AggregateRoot<Guid>
{
    public const string RegistrationUsernamePrefix = "customer-";

    private User() { }

    private User(
        Guid id,
        string firstName,
        string lastName,
        string email,
        string mobile,
        string? identityId,
        DateTime now,
        string? passwordHash) : base(id)
    {
        FirstName = firstName;
        LastName = lastName;
        Username = email;
        PasswordHash = passwordHash;
        Email = email;
        Mobile = mobile;
        IdentityId = identityId;
        MaxActiveDevices = DeviceTrustPolicy.DefaultMaxActiveDevices;
        DeviceAccessIntervalHours = DeviceTrustPolicy.DefaultDeviceAccessIntervalHours;
        SecurityStamp = Guid.NewGuid();
        CreatedAt = now;
        UpdatedAt = now;
    }

    private readonly List<Role> _roles = [];

    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string? Username { get; private set; }
    public string? PasswordHash { get; private set; }
    public string? Email { get; private set; }
    public string Mobile { get; private set; }
    public string? Position { get; private set; }
    public bool EmailVerified { get; private set; }
    public bool MobileVerified { get; private set; }
    public UserStatus Status { get; private set; }
    public string? IdentityId { get; private set; }
    public string? RegistrationProof { get; private set; }
    public DateTime? RegistrationProofExpiresAtUtc { get; private set; }
    public int MaxActiveDevices { get; private set; }
    public int DeviceAccessIntervalHours { get; private set; }
    public Guid SecurityStamp { get; private set; }
    public byte[] RowVersion { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyCollection<Role> Roles => _roles.AsReadOnly();

    public static User Create(
        string firstName,
        string lastName,
        string email,
        string mobile,
        string? identityId,
        DateTime now,
        string? passwordHash = null)
    {
        string? normalizedIdentityId = string.IsNullOrWhiteSpace(identityId) ? null : identityId.Trim();
        Guid id = normalizedIdentityId is not null ? Guid.Parse(normalizedIdentityId) : Guid.NewGuid();
        var user = new User(
            id,
            firstName,
            lastName,
            email,
            mobile,
            normalizedIdentityId,
            now,
            passwordHash);

        user.Raise(new UserRegisteredDomainEvent(user.Id));

        return user;
    }

    public void SetDevicePolicy(int maxActiveDevices, int deviceAccessIntervalHours, DateTime now)
    {
        MaxActiveDevices = DeviceTrustPolicy.NormalizeLimit(maxActiveDevices);
        DeviceAccessIntervalHours = DeviceTrustPolicy.NormalizeIntervalHours(deviceAccessIntervalHours);
        UpdatedAt = now;
    }

    public static User CreatePendingCustomer(
        Guid identityId, string firstName, string lastName, string email, string mobile,
        string passwordHash, string registrationProof, DateTime expiresAtUtc, DateTime now, string? registrationUsername = null) =>
        new(identityId, firstName, lastName, email, mobile, identityId.ToString(), now, passwordHash)
        {
            Status = UserStatus.PendingCustomerMobileVerification,
            Username = registrationUsername ?? mobile,
            RegistrationProof = registrationProof,
            RegistrationProofExpiresAtUtc = expiresAtUtc
        };

    public Result ConfirmCustomerMobile(string mobile, string nationalCode, string proof, Role customerRole, DateTime now)
    {
        if (!CanConfirmCustomerMobile(now) || Mobile != mobile
            || !string.Equals(RegistrationProof, proof, StringComparison.Ordinal)
            || !customerRole.IsActive || customerRole.Application != ApplicationType.Customer)
        {
            return Result.Failure(UserErrors.AccountNotActive);
        }

        Result role = AddRole(customerRole);
        if (role.IsFailure)
        {
            return role;
        }

        MobileVerified = true;
        RegistrationProof = null;
        RegistrationProofExpiresAtUtc = null;
        Status = UserStatus.Active;
        UpdatedAt = now;
        Raise(new CustomerMobileConfirmedDomainEvent(Id, FirstName, LastName, Mobile, nationalCode));
        return Result.Success();
    }

    public bool CanConfirmCustomerMobile(DateTime now) =>
        Status == UserStatus.PendingCustomerMobileVerification
        && RegistrationProof is not null
        && RegistrationProofExpiresAtUtc is DateTime expiry
        && expiry > now;

    public void RenewCustomerRegistration(DateTime expiry, DateTime now)
    {
        if (Status == UserStatus.PendingCustomerMobileVerification)
        {
            RegistrationProofExpiresAtUtc = expiry;
            UpdatedAt = now;
        }
    }

    public void RotateSecurityStamp(DateTime now)
    {
        SecurityStamp = Guid.NewGuid();
        UpdatedAt = now;
    }
    public void Update(
        string firstName,
        string lastName,
        string? username,
        string? email,
        string mobile,
        string? position,
        DateTime now)
    {
        string normalizedFirstName = firstName.Trim();
        string normalizedLastName = lastName.Trim();
        string? normalizedUsername = NormalizeOptional(username, 150);
        string? normalizedEmail = NormalizeOptional(email, 250);
        string normalizedMobile = mobile.Trim();
        string? normalizedPosition = NormalizeOptional(position, 100);
        bool nameChanged = FirstName != normalizedFirstName || LastName != normalizedLastName;
        bool unchanged = !nameChanged
            && Username == normalizedUsername
            && Email == normalizedEmail
            && Mobile == normalizedMobile
            && Position == normalizedPosition;
        if (unchanged)
        {
            return;
        }

        FirstName = normalizedFirstName;
        LastName = normalizedLastName;
        Username = normalizedUsername;
        Email = normalizedEmail;
        Mobile = normalizedMobile;
        Position = normalizedPosition;
        UpdatedAt = now;
        if (nameChanged)
        {
            Raise(new UserProfileUpdatedDomainEvent(Id, FirstName, LastName));
        }
    }

    public void SetPasswordHash(string passwordHash, DateTime now)
    {
        PasswordHash = passwordHash;
        SecurityStamp = Guid.NewGuid();
        UpdatedAt = now;
    }   
    
    public void SetIdentity(string identityId, DateTime now)
    {
        IdentityId = identityId;
        SecurityStamp = Guid.NewGuid();
        UpdatedAt = now;
    }

    public void UpdatePosition(string? position, DateTime now)
    {
        string? normalizedPosition = NormalizeOptional(position, 100);
        if (Position == normalizedPosition)
        {
            return;
        }

        Position = normalizedPosition;
        UpdatedAt = now;
    }

    public Result SetStatus(UserStatus status, DateTime now)
    {
        if (Status == UserStatus.PendingCustomerMobileVerification
            || status == UserStatus.PendingCustomerMobileVerification)
        {
            return Result.Failure(UserErrors.AccountNotActive);
        }

        if (Status == status)
        {
            return Result.Success();
        }

        Status = status;
        UpdatedAt = now;
        return Result.Success();
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= maxLength ? text : text[..maxLength];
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
