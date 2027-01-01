using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain;

public static class SalesAiErrors
{
    public static readonly Error Invalid = Error.Problem("SalesAi.Invalid", "The sales intelligence request is invalid");
    public static readonly Error NotFound = Error.NotFound("SalesAi.NotFound", "The sales intelligence record was not found");
    public static readonly Error InvalidCursor = Error.Problem("SalesAi.InvalidCursor", "The sales intelligence cursor is invalid");
    public static readonly Error InvalidTransition = Error.Problem("SalesAi.InvalidTransition", "The record cannot move to that status");
    public static readonly Error DailyCapExceeded = Error.Problem("SalesAi.DailyCapExceeded", "The daily offer cap for this policy has been reached");
    public static readonly Error ProductNotOrderable = Error.Problem("SalesAi.ProductNotOrderable", "این کالا برای فروشگاه انتخاب شده قابل سفارش نیست.");
    public static readonly Error ProductNotInCatalog = Error.NotFound("SalesAi.ProductNotInCatalog", "کالا در کاتالوگ پیدا نشد.");
    public static readonly Error ProductLookupUnknown = Error.Problem("SalesAi.ProductLookupUnknown", "وجود کالا در کاتالوگ قابل بررسی نیست. دوباره تلاش کنید.");
    public static readonly Error PurchasabilityUnknown = Error.Problem("SalesAi.PurchasabilityUnknown", "قابلیت خرید کالا برای این فروشگاه قابل تایید نیست. دوباره تلاش کنید.");
    public static readonly Error OutreachBlocked = Error.Problem("SalesAi.OutreachBlocked", "Visit outreach is blocked by consent or channel kill-switch");
    public static readonly Error CartApplyFailed = Error.Problem("SalesAi.CartApplyFailed", "The offer could not be applied to the cart");

    public static Error PolicyBlocked(string reason) =>
        Error.Problem("SalesAi.PolicyBlocked", string.IsNullOrWhiteSpace(reason) ? "The suggestion violates an active sales policy" : reason.Trim());
}
