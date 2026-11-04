using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.RecordConsents;

public sealed record RecordConsentCommand(
    Guid? UserId,
    string? Destination,
    IntelChannel Channel,
    ConsentDecision Decision,
    ConsentPurpose Purpose = ConsentPurpose.Marketing,
    Guid? CustomerId = null,
    string? Source = null,
    string? Notes = null) : ICommand<Guid>;
