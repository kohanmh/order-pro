using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

public sealed record Customer360(IReadOnlyList<Customer360Event> Events, IReadOnlyList<ListedConsent> Consents, IReadOnlyList<ListedScore> Scores, IReadOnlyList<Guid> SegmentIds);
