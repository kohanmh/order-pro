namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record UpsellLine(Guid ProductId, string ProductName, int Quantity, long UnitPriceMinorUnits);
