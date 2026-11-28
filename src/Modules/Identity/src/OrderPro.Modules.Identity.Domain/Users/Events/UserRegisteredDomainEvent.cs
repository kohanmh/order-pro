
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.Users.Events;

public sealed class UserRegisteredDomainEvent(Guid userId) : DomainEvent
{
    public Guid UserId { get; init; } = userId;
}