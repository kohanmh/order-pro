using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries;

public sealed record ListMobileConsentsQuery(
    Guid UserId,
    string SearchTerm = "") : IQuery<IReadOnlyList<MobileConsentResponse>>;
