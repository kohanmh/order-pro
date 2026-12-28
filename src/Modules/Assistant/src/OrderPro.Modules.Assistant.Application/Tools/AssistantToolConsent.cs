namespace OrderPro.Modules.Assistant.Application.Tools;

internal static class AssistantToolConsent
{
    internal static bool Allows(string tool, string? userMessage, IReadOnlyList<string>? recentUserMessages, bool explicitCartWrite)
    {
        if (userMessage is null || !NeedsConsent(tool))
        {
            return true;
        }

        if (explicitCartWrite && tool == "add_to_cart")
        {
            return true;
        }

        string current = userMessage.Trim();
        if (AsksForFinalOrder(current))
        {
            return false;
        }

        if (HasClearIntent(tool, current))
        {
            return true;
        }

        if (!IsConfirmation(current) || recentUserMessages is null)
        {
            return false;
        }

        return recentUserMessages.Any(previous => HasClearIntent(tool, previous) && !AsksForFinalOrder(previous));
    }

    internal static bool NeedsConsent(string tool) => tool is
        "add_to_cart" or "remove_from_cart" or "reorder_to_cart" or "fill_cart_from_history"
        or "fill_shelf_from_filters" or "propose_customer_memory" or "apply_personalized_offer"
        or "reject_personalized_offer" or "complete_visit_mission" or "request_credit_offer"
        or "schedule_visit_followup" or "apply_visit_draft_to_cart" or "complete_scheduled_visit"
        or "generate_personalized_offers" or "detect_sales_opportunities" or "preview_checkout";

    private static bool AsksForFinalOrder(string text) =>
        text.Contains("سفارش را نهایی", StringComparison.Ordinal)
        || text.Contains("ثبت نهایی سفارش", StringComparison.Ordinal)
        || text.Contains("سفارش نهایی", StringComparison.Ordinal);

    private static bool IsConfirmation(string text) =>
        text.Contains("تأیید می\u200Cکنم", StringComparison.Ordinal)
        || text.Contains("تایید میکنم", StringComparison.Ordinal)
        || text.Contains("تایید می\u200Cکنم", StringComparison.Ordinal)
        || text.Contains("بله انجام بده", StringComparison.Ordinal);

    private static bool HasClearIntent(string tool, string text) => tool switch
    {
        "add_to_cart" => ContainsAny(text, "اضافه", "بیفز", "بگذار", "add"),
        "remove_from_cart" => ContainsAny(text, "حذف", "بردار", "remove"),
        "reorder_to_cart" => ContainsAny(text, "تکرار سفارش", "دوباره سفارش", "reorder"),
        "fill_cart_from_history" => ContainsAny(text, "سابقه", "خرید قبلی", "سبد معمول"),
        "fill_shelf_from_filters" => ContainsAny(text, "پر کن", "قفسه", "فیلتر"),
        "propose_customer_memory" => ContainsAny(text, "به خاطر", "ترجیح", "یادت باشد", "ثبت کن"),
        "apply_personalized_offer" => ContainsAny(text, "اعمال", "پیشنهاد را اضافه", "پیشنهاد را بگذار"),
        "reject_personalized_offer" => ContainsAny(text, "رد", "نمی خواهم", "نمی\u200Cخواهم"),
        "complete_visit_mission" or "complete_scheduled_visit" => ContainsAny(text, "ویزیت", "مأموریت", "ماموریت", "ببند"),
        "request_credit_offer" => ContainsAny(text, "درخواست اعتبار", "اعتبار می خواهم", "اعتبار می\u200Cخواهم"),
        "schedule_visit_followup" => ContainsAny(text, "پیگیری", "اطلاع بده", "پیام بفرست"),
        "apply_visit_draft_to_cart" => ContainsAny(text, "پیش نویس", "پیش\u200Cنویس", "پیش نویس ویزیت"),
        "generate_personalized_offers" => ContainsAny(text, "پیشنهاد بساز", "پیشنهاد شخصی"),
        "detect_sales_opportunities" => ContainsAny(text, "فرصت", "فرصت فروش"),
        "preview_checkout" => ContainsAny(text, "پیش فاکتور", "پیش\u200Cفاکتور", "پیش نمایش", "پیش\u200Cنمایش"),
        _ => true
    };

    private static bool ContainsAny(string text, params string[] parts) =>
        parts.Any(part => text.Contains(part, StringComparison.OrdinalIgnoreCase));
}
