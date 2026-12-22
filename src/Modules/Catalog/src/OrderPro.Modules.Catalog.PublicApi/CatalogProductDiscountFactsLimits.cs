namespace OrderPro.Modules.Catalog.PublicApi;

/// <summary>
/// Catalog discount-facts batch contract. Callers must not raise this cap.
/// </summary>
public static class CatalogProductDiscountFactsLimits
{
    public const int MaxProductIds = 100;
}
