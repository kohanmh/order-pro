namespace OrderPro.Modules.Ordering.Domain.Checkout;

public static class CheckoutErrors
{
    public static readonly Error InvalidTaxInputs =
        Error.Problem("Checkout.InvalidTaxInputs", "Tax inputs are outside their valid range");

    public static readonly Error PreflightIncomplete =
        Error.Problem("Checkout.PreflightIncomplete", "checkout_preflight_incomplete");

    public static readonly Error InvalidHistoricalBasket =
        Error.Problem("Checkout.InvalidHistoricalBasket", "Historical basket lines must have a product and positive quantity");
}
