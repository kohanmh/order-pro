using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

public sealed record ListConsentsQuery(int Take) : IQuery<IReadOnlyList<ListedConsent>>;
