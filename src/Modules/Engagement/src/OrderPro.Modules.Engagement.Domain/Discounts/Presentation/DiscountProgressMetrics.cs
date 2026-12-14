namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountProgressMetrics
{
    public const string None = "none";
    public const string Quantity = "quantity";
    public const string Amount = "amount";
    public const string Items = "items";
    /// <summary>Counted/target are milli-cartons (1000 = 1.000 carton) for aggregate carton schemes.</summary>
    public const string CartonShare = "carton_share";
}
