using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Events;

namespace OrderPro.Modules.Identity.UnitTests.Users;

public sealed class CustomerRegistrationTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Pending_registration_requires_the_original_mobile_and_verified_pair()
    {
        User user = Pending();
        Role role = CustomerRole();

        Assert.False(user.SetStatus(UserStatus.Active, Now).IsSuccess);
        Assert.False(user.ConfirmCustomerMobile("09120000001", "0000000000", "valid-proof", role, Now).IsSuccess);
        Assert.False(user.ConfirmCustomerMobile(user.Mobile, "0000000000", "wrong-proof", role, Now).IsSuccess);
        Assert.False(user.ConfirmCustomerMobile(user.Mobile, "0000000000", "valid-proof", role, Now.AddDays(1)).IsSuccess);
        Assert.Equal(UserStatus.PendingCustomerMobileVerification, user.Status);
        Assert.False(user.MobileVerified);
        Assert.Empty(user.Roles);
    }

    [Fact]
    public void Verified_registration_activates_and_assigns_the_customer_role_once()
    {
        User user = Pending();
        Role role = CustomerRole();

        Assert.True(user.ConfirmCustomerMobile(user.Mobile, "0000000000", "valid-proof", role, Now).IsSuccess);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.True(user.MobileVerified);
        Assert.Null(user.RegistrationProof);
        Assert.Same(role, Assert.Single(user.Roles));
        Assert.False(user.ConfirmCustomerMobile(user.Mobile, "0000000000", "valid-proof", role, Now).IsSuccess);
        Assert.IsType<CustomerMobileConfirmedDomainEvent>(Assert.Single(user.DomainEvents()));
    }

    [Fact]
    public void Login_and_registration_have_different_otp_purposes()
    {
        var login = OtpCode.Issue("09120000000", "hash", Now, Now.AddMinutes(2));
        var registration = OtpCode.Issue("09120000000", "hash", Now, Now.AddMinutes(2), OtpPurpose.CustomerRegistration);

        Assert.Equal(OtpPurpose.Login, login.Purpose);
        Assert.Equal(OtpPurpose.CustomerRegistration, registration.Purpose);
    }

    private static User Pending() =>
        User.CreatePendingCustomer(Guid.NewGuid(), "First", "Last", "customer@example.test",
            "09120000000", "encrypted-password", "valid-proof", Now.AddMinutes(30), Now);

    private static Role CustomerRole() => Role.Create("Customer", ApplicationType.Customer, [], Now).Value;
}
