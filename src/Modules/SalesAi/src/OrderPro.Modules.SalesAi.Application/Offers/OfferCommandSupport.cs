using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers;

internal static class OfferCommandSupport
{
    public static Result<OfferKind> ParseKind(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return OfferKind.Sku;
        }

        string compact = string.Concat(value.Where(char.IsAsciiLetterOrDigit));
        if (compact.Length == 0)
        {
            return OfferKind.Sku;
        }

        if (Enum.TryParse(compact, ignoreCase: true, out OfferKind parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        return compact.ToLowerInvariant() switch
        {
            "sku" or "singleitem" or "single" => OfferKind.Sku,
            "volumeladder" or "volume" or "ladder" or "tensionselling" => OfferKind.VolumeLadder,
            "basket" or "cart" or "competitivebasket" => OfferKind.Basket,
            "credit" => OfferKind.Credit,
            "completionbundle" or "stockcompletion" or "replenish" => OfferKind.CompletionBundle,
            _ => Result.Failure<OfferKind>(SalesAiErrors.Invalid)
        };
    }

    public static Result<OfferStatus> ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return OfferStatus.Proposed;
        }

        string compact = string.Concat(value.Where(char.IsAsciiLetterOrDigit));
        if (compact.Length == 0)
        {
            return OfferStatus.Proposed;
        }

        if (Enum.TryParse(compact, ignoreCase: true, out OfferStatus parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        return compact.ToLowerInvariant() switch
        {
            "draft" => OfferStatus.Draft,
            "active" => OfferStatus.Active,
            "proposed" => OfferStatus.Proposed,
            "presented" => OfferStatus.Presented,
            "accepted" => OfferStatus.Accepted,
            "applied" => OfferStatus.Applied,
            "rejected" => OfferStatus.Rejected,
            "expired" => OfferStatus.Expired,
            _ => Result.Failure<OfferStatus>(SalesAiErrors.Invalid)
        };
    }

    public static Result<OfferApprovalStatus> ParseApproval(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return OfferApprovalStatus.AutoApproved;
        }

        string compact = string.Concat(value.Where(char.IsAsciiLetterOrDigit));
        if (compact.Length == 0)
        {
            return OfferApprovalStatus.AutoApproved;
        }

        if (Enum.TryParse(compact, ignoreCase: true, out OfferApprovalStatus parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        return compact.ToLowerInvariant() switch
        {
            "autoapproved" or "policyautoapproved" => OfferApprovalStatus.AutoApproved,
            "pendingmanager" or "pending" => OfferApprovalStatus.PendingManager,
            "approved" => OfferApprovalStatus.Approved,
            "rejected" => OfferApprovalStatus.Rejected,
            _ => Result.Failure<OfferApprovalStatus>(SalesAiErrors.Invalid)
        };
    }
}
