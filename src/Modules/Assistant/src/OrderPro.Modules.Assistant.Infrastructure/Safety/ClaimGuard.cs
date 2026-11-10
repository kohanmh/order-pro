using System.Text.RegularExpressions;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class ClaimGuard : IClaimGuard
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly Regex[] WeakCartClaims =
    [
        Rx(@"سبد[^.،؛!؟\n]{0,50}(آماده|حاضر|کامل)"),
        Rx(@"(چیدم|چیده شد)[^.،؛!؟\n]{0,20}سبد")
    ];

    private static readonly Regex[] StrongCartClaims =
    [
        Rx(@"سبد[^.،؛!؟\n]{0,40}(پر شد|پر شده|پر کردم|پر کرده\u200cام|پرش کردم)"),
        Rx(@"سبد[^.،؛!؟\n]{0,40}(چیدم|چیده شد|چیده شده|آماده شد)"),
        Rx(@"(اضافه کردم|افزودم)[^.،؛!؟\n]{0,25}به سبد"),
        Rx(@"به سبد[^.،؛!؟\n]{0,25}(اضافه کردم|افزودم)")
    ];

    private static readonly Regex[] OrderClaims =
    [
        Rx(@"سفارش[^.،؛!؟\n]{0,40}(ثبت شد|ثبت کردم|ثبت گردید|ثبت شده)"),
        Rx(@"(ثبت کردم|ثبت شد)[^.،؛!؟\n]{0,25}سفارش")
    ];

    private static readonly Regex[] PriceClaims =
    [
        Rx(@"(قیمت|مبلغ)[^.،؛!؟\n]{0,30}\d"),
        Rx(@"\d[\d٬,]{2,}[^.،؛!؟\n]{0,15}(تومان|ریال)")
    ];

    private static readonly Regex[] StockClaims =
    [
        Rx(@"(موجود|ناموجود|تمام شده|موجودی)[^.،؛!؟\n]{0,40}(است|نیست|دارد|ندارد|شد)"),
        Rx(@"(قابل سفارش|غیرقابل سفارش)")
    ];

    private const string UnearnedCart =
        "افزودن محصول به سبد انجام نشد. سبد تغییر نکرد، چون هیچ ابزار تغییر سبد موفق نشد.";

    private const string UnearnedOrder =
        "No order was placed. Checkout requires an explicit confirmed tool result.";

    public string Sanitize(string userText, string assistantText, ClaimEvidence evidence, string mode = "enforce")
    {
        string text = assistantText ?? string.Empty;
        if (string.Equals(mode, "observe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase))
        {
            _ = userText;
            return text.Trim();
        }

        if (!CartReadReply.IsShowRequest(userText)
            && !evidence.CartMutated
            && StrongCartClaims.Any(pattern => pattern.IsMatch(text)))
        {
            return UnearnedCart;
        }

        if (!CartReadReply.IsShowRequest(userText)
            && !evidence.CartMutated
            && WeakCartClaims.Any(pattern => pattern.IsMatch(text)))
        {
            return UnearnedCart;
        }

        if (!evidence.OrderPlaced && OrderClaims.Any(pattern => pattern.IsMatch(text)))
        {
            return UnearnedOrder;
        }

        if (!evidence.HasPriceEvidence && PriceClaims.Any(pattern => pattern.IsMatch(text)))
        {
            text = PriceClaims.Aggregate(text, (current, pattern) => pattern.Replace(current, string.Empty));
        }

        if (!evidence.HasStockEvidence && StockClaims.Any(pattern => pattern.IsMatch(text)))
        {
            text = StockClaims.Aggregate(text, (current, pattern) => pattern.Replace(current, string.Empty));
        }

        text = text.Trim();
        if (text.Length == 0 || FinanceReadReply.IsUnsafe(text))
        {
            if (CartReadReply.IsShowRequest(userText))
            {
                return "سبد خرید خوانده نشد.";
            }

            if (FinanceReadReply.IsRequest(userText))
            {
                return FinanceReadReply.Unavailable;
            }

            return "پاسخ تاییدشده ای از ابزار در دست نیست.";
        }

        return text;
    }

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.Compiled, RegexTimeout);
}
