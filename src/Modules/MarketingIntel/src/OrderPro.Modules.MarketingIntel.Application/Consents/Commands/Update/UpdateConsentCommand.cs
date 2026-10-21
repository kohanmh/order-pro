using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Update;

public sealed record UpdateConsentCommand(
    Guid Id,
    Guid? UserId,
    Guid? CustomerId,
    string? Destination,
    IntelChannel Channel,
    ConsentDecision Decision,
    ConsentPurpose Purpose,
    string? Source,
    string? Notes) : ICommand;
