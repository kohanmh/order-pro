using System.Text.RegularExpressions;

namespace OrderPro.Modules.Assistant.Application.Tools;

internal static class AssistantToolConsent
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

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
        if (AsksForFinalOrder(current)
            || IsQuestionOrPreview(current)
            || IsNegatedAction(tool, current)
            || IsDeferredAction(current)
            || IsDisplayOnly(current))
        {
            return false;
        }

        if (HasClearIntent(tool, current))
        {
            return true;
        }

        if (!IsConfirmation(current) || recentUserMessages is null || recentUserMessages.Count == 0)
        {
            return false;
        }

        string previous = recentUserMessages[^1];
        return HasClearIntent(tool, previous)
            && !AsksForFinalOrder(previous)
            && !IsQuestionOrPreview(previous)
            && !IsNegatedAction(tool, previous)
            && !IsDeferredAction(previous);
    }

    private static bool IsDeferredAction(string text) =>
        ContainsPhrase(text, "الان نه")
        || ContainsPhrase(text, "فعلاً نه")
        || ContainsPhrase(text, "فعلا نه")
        || ContainsPhrase(text, "بعداً")
        || ContainsPhrase(text, "بعدا");

    internal static bool NeedsConsent(string tool) => tool is
        "add_to_cart" or "remove_from_cart" or "reorder_to_cart" or "fill_cart_from_history"
        or "fill_shelf_from_filters" or "propose_customer_memory" or "apply_personalized_offer"
        or "reject_personalized_offer" or "complete_visit_mission" or "request_credit_offer"
        or "schedule_visit_followup" or "apply_visit_draft_to_cart" or "complete_scheduled_visit"
        or "generate_personalized_offers" or "detect_sales_opportunities" or "preview_checkout";

    private static bool AsksForFinalOrder(string text) =>
        ContainsPhrase(text, "سفارش را نهایی")
        || ContainsPhrase(text, "ثبت نهایی سفارش")
        || ContainsPhrase(text, "سفارش نهایی");

    private static bool IsConfirmation(string text) =>
        ContainsPhrase(text, "تأیید می\u200Cکنم")
        || ContainsPhrase(text, "تایید میکنم")
        || ContainsPhrase(text, "تایید می\u200Cکنم")
        || ContainsPhrase(text, "بله انجام بده")
        || string.Equals(text, "بله", StringComparison.Ordinal);

    private static bool IsQuestionOrPreview(string text)
    {
        if (text.Contains('؟', StringComparison.Ordinal) || text.Contains('?', StringComparison.Ordinal))
        {
            return true;
        }

        return ContainsPhrase(text, "اگر ")
            || ContainsPhrase(text, "چقدر")
            || ContainsPhrase(text, "چه روز")
            || ContainsPhrase(text, "چیست")
            || ContainsPhrase(text, "نحوه");
    }

    private static bool IsDisplayOnly(string text) =>
        ContainsPhrase(text, "فقط ")
        && (ContainsPhrase(text, "نشان بده")
            || ContainsPhrase(text, "بگو")
            || ContainsPhrase(text, "بررسی کن"));

    private static bool IsNegatedAction(string tool, string text)
    {
        if (ContainsPhrase(text, "نکن")
            || ContainsPhrase(text, "نکنید")
            || ContainsPhrase(text, "نده")
            || ContainsPhrase(text, "نشود")
            || ContainsPhrase(text, "ذخیره نکن")
            || ContainsPhrase(text, "ثبت نکن")
            || ContainsPhrase(text, "اضافه نکن"))
        {
            return true;
        }

        return tool switch
        {
            "reject_personalized_offer" => false,
            _ => ContainsPhrase(text, "نمی خواهم") || ContainsPhrase(text, "نمی\u200Cخواهم")
        };
    }

    private static bool HasClearIntent(string tool, string text) => tool switch
    {
        "add_to_cart" => ContainsPhrase(text, "اضافه کن")
            || ContainsPhrase(text, "اضافه کنید")
            || ContainsPhrase(text, "بیفز")
            || ContainsPhrase(text, "بگذار")
            || ContainsPhrase(text, "add"),
        "remove_from_cart" => ContainsPhrase(text, "حذف")
            || ContainsPhrase(text, "بردار")
            || ContainsPhrase(text, "remove"),
        "reorder_to_cart" => ContainsPhrase(text, "تکرار سفارش")
            || ContainsPhrase(text, "دوباره سفارش")
            || ContainsPhrase(text, "دوباره بزن")
            || ContainsPhrase(text, "reorder"),
        "fill_cart_from_history" => ContainsPhrase(text, "سابقه")
            || ContainsPhrase(text, "خرید قبلی")
            || ContainsPhrase(text, "سبد معمول"),
        "fill_shelf_from_filters" => ContainsPhrase(text, "پر کن")
            || ContainsPhrase(text, "قفسه را پر")
            || ContainsPhrase(text, "از فیلتر"),
        "propose_customer_memory" => ContainsPhrase(text, "به خاطر")
            || ContainsPhrase(text, "ترجیح")
            || ContainsPhrase(text, "یادت باشد")
            || ContainsPhrase(text, "ثبت کن"),
        "apply_personalized_offer" => ContainsPhrase(text, "اعمال")
            || ContainsPhrase(text, "پیشنهاد را اضافه")
            || ContainsPhrase(text, "پیشنهاد را بگذار"),
        "reject_personalized_offer" => ContainsToken(text, "رد")
            || ContainsPhrase(text, "رد کن")
            || ContainsPhrase(text, "نمی خواهم")
            || ContainsPhrase(text, "نمی\u200Cخواهم"),
        "complete_visit_mission" or "complete_scheduled_visit" => ContainsPhrase(text, "ویزیت را ببند")
            || ContainsPhrase(text, "ویزیت را تمام")
            || ContainsPhrase(text, "مأموریت را تمام")
            || ContainsPhrase(text, "ماموریت را تمام")
            || ContainsPhrase(text, "ببند"),
        "request_credit_offer" => ContainsPhrase(text, "درخواست اعتبار")
            || ContainsPhrase(text, "اعتبار می خواهم")
            || ContainsPhrase(text, "اعتبار می\u200Cخواهم"),
        "schedule_visit_followup" => ContainsPhrase(text, "پیگیری کن")
            || ContainsPhrase(text, "پیگیری را بفرست")
            || ContainsPhrase(text, "اطلاع بده")
            || ContainsPhrase(text, "پیام بفرست"),
        "apply_visit_draft_to_cart" => ContainsPhrase(text, "پیش نویس")
            || ContainsPhrase(text, "پیش\u200Cنویس")
            || ContainsPhrase(text, "پیش نویس ویزیت"),
        "generate_personalized_offers" => ContainsPhrase(text, "پیشنهاد بساز")
            || ContainsPhrase(text, "پیشنهاد شخصی"),
        "detect_sales_opportunities" => ContainsPhrase(text, "فرصت فروش")
            || ContainsPhrase(text, "فرصت"),
        "preview_checkout" => ContainsPhrase(text, "پیش فاکتور")
            || ContainsPhrase(text, "پیش\u200Cفاکتور")
            || ContainsPhrase(text, "پیش نمایش")
            || ContainsPhrase(text, "پیش\u200Cنمایش"),
        _ => true
    };

    private static bool ContainsPhrase(string text, string phrase) =>
        text.Contains(phrase, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsToken(string text, string token)
    {
        foreach (Match match in Regex.Matches(
                     text,
                     @"[\p{L}\p{N}]+",
                     RegexOptions.CultureInvariant,
                     MatchTimeout))
        {
            if (string.Equals(match.Value, token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
