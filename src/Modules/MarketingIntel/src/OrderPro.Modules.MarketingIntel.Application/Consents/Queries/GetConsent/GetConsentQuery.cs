using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;

public sealed record GetConsentQuery(Guid Id) : IQuery<ConsentResponse>;
