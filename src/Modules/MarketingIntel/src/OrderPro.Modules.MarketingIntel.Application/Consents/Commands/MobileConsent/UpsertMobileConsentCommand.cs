using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.MobileConsent;

public sealed record UpsertMobileConsentCommand(
    Guid UserId,
    Guid? CustomerId,
    string Purpose,
    string Channel,
    string Status) : ICommand<Guid>;
