using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Identity.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class CustomerMobileConfirmedIntegrationEvent(
    Guid id, DateTime occurredOnUtc, Guid userId,
    string firstName, string lastName, string mobile, string nationalCode) : IntegrationEvent(id, occurredOnUtc)
{
    public Guid UserId { get; } = userId;
    public string FirstName { get; } = firstName;
    public string LastName { get; } = lastName;
    public string Mobile { get; } = mobile;
    public string NationalCode { get; } = nationalCode;
}
