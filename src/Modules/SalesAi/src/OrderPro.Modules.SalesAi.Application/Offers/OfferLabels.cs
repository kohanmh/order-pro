using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers;

internal static class OfferLabels
{
    public static string KindToPersian(string? value)
    {
        Result<OfferKind> parsed = OfferCommandSupport.ParseKind(value);
        if (parsed.IsFailure)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        return parsed.Value switch
        {
            OfferKind.Sku => "کالای تکی",
            OfferKind.VolumeLadder => "پله حجمی",
            OfferKind.Basket => "معامله سبد",
            OfferKind.Credit => "آفر اعتباری",
            OfferKind.CompletionBundle => "بسته تکمیل موجودی",
            _ => parsed.Value.ToString()
        };
    }

    public static string StatusToPersian(string? value)
    {
        Result<OfferStatus> parsed = OfferCommandSupport.ParseStatus(value);
        if (parsed.IsFailure)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        return parsed.Value switch
        {
            OfferStatus.Draft => "پیش نویس",
            OfferStatus.Active => "فعال",
            OfferStatus.Proposed => "پیشنهادی",
            OfferStatus.Presented => "ارائه شده",
            OfferStatus.Accepted => "پذیرفته شده",
            OfferStatus.Applied => "اعمال شده در سبد",
            OfferStatus.Rejected => "رد شده",
            OfferStatus.Expired => "منقضی",
            _ => parsed.Value.ToString()
        };
    }

    public static string[] KindsMatching(string term) =>
        Matching(term, Enum.GetNames<OfferKind>(), KindToPersian);

    public static string[] StatusesMatching(string term) =>
        Matching(term, Enum.GetNames<OfferStatus>(), StatusToPersian);

    public static string ApprovalToPersian(string? value)
    {
        Result<OfferApprovalStatus> parsed = OfferCommandSupport.ParseApproval(value);
        if (parsed.IsFailure)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        return parsed.Value switch
        {
            OfferApprovalStatus.AutoApproved => "تأیید خودکار سیاست",
            OfferApprovalStatus.PendingManager => "در انتظار مدیر فروش",
            OfferApprovalStatus.Approved => "تأیید مدیر",
            OfferApprovalStatus.Rejected => "رد مدیر",
            _ => parsed.Value.ToString()
        };
    }

    private static string[] Matching(string term, string[] names, Func<string, string> toPersian) =>
        [
            .. names.Where(name =>
                name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || toPersian(name).Contains(term, StringComparison.OrdinalIgnoreCase))
        ];
}
