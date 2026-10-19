namespace OrderPro.Modules.SalesAi.Domain.Policies;

public sealed record SalesPolicyRules(string Code, int Priority, decimal? MaxDiscountPercent, int? MaxOffersPerDay);
