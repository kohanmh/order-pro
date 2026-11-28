
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.Users.Events;

public sealed class UserProfileUpdatedDomainEvent(Guid userId, string firstName, string lastName) : DomainEvent
{
    public Guid UserId { get; init; } = userId;

    public string FirstName { get; init; } = firstName;

    public string LastName { get; init; } = lastName;
}