namespace OrderPro.Modules.MarketingIntel.Application.Events;

internal static class CustomerEventLabels
{
    public static string TypeToPersian(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim() switch
        {
            "customer_registered" => "ثبت نام مشتری",
            "page_viewed" => "مشاهده صفحه",
            "product_viewed" => "مشاهده محصول",
            "search_performed" => "جستجو",
            "cart_item_added" => "افزودن به سبد",
            "checkout_started" => "شروع تسویه",
            "order_completed" => "تکمیل سفارش",
            "campaign_message_sent" => "ارسال پیام کمپین",
            "campaign_clicked" => "کلیک کمپین",
            "consent_changed" => "تغییر رضایت",
            "wishlist_added" => "افزودن به علاقمندی",
            _ => value.Trim()
        };
    }

    public static string SourceToPersian(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim() switch
        {
            "server" or "Server" or "1" => "سرور",
            "client" or "Client" or "2" => "کلاینت",
            _ => value.Trim()
        };
    }

    public static string[] TypesMatching(string term) =>
        Matching(term, ["customer_registered", "page_viewed", "product_viewed", "search_performed", "cart_item_added", "checkout_started", "order_completed", "campaign_message_sent", "campaign_clicked", "consent_changed", "wishlist_added"], TypeToPersian);

    public static string[] SourcesMatching(string term) =>
        Matching(term, ["server", "client", "Server", "Client", "1", "2"], SourceToPersian);

    private static string[] Matching(string term, string[] names, Func<string?, string> toPersian) =>
        [
            .. names.Where(name =>
                name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || toPersian(name).Contains(term, StringComparison.OrdinalIgnoreCase))
        ];
}
