namespace OrderPro.Modules.Ordering.Domain.Checkout;

public static class CheckoutErrors
{
    public static readonly Error InvalidTaxInputs =
        Error.Problem("Checkout.InvalidTaxInputs", "اطلاعات ورودی مالیات خارج از محدوده مجاز است.");

    public static readonly Error PreflightIncomplete =
        Error.Problem("Checkout.PreflightIncomplete", "بررسی های اولیه تسویه حساب کامل نشده است.");

    public static readonly Error InvalidHistoricalBasket =
        Error.Problem("Checkout.InvalidHistoricalBasket", "ردیف های سبد خرید تاریخی باید دارای شناسه محصول و تعداد مثبت باشند.");
}