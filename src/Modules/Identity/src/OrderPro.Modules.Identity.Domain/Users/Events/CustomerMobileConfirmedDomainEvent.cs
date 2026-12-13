namespace OrderPro.Modules.Identity.Domain.Users.Events;

public sealed class CustomerMobileConfirmedDomainEvent(
    Guid userId, string firstName, string lastName, string mobile, string nationalCode) : DomainEvent
{
    public Guid UserId { get; } = userId;
    public string FirstName { get; } = firstName;
    public string LastName { get; } = lastName;
    public string Mobile { get; } = mobile;
    public string NationalCode { get; } = nationalCode;
}
