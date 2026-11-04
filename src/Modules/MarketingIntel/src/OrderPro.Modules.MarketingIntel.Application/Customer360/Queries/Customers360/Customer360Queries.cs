using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

public sealed record ListedScore(string ScoreName, decimal Value, DateTime ComputedAtUtc);
