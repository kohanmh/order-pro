using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities;

internal static class SalesOpportunityCommandSupport
{
    public static Result<OpportunityType> ParseOpportunityType(string? value, OpportunityType fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string compact = string.Concat(value.Where(char.IsAsciiLetterOrDigit));
        if (compact.Length == 0)
        {
            return fallback;
        }

        if (Enum.TryParse(compact, ignoreCase: true, out OpportunityType parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        return compact.ToLowerInvariant() switch
        {
            "replenish" or "restock" or "stockcompletion" => OpportunityType.Replenish,
            "abandonedcart" or "abandoned" or "cart" => OpportunityType.AbandonedCart,
            "winback" => OpportunityType.Winback,
            "crosssell" or "cross" => OpportunityType.CrossSell,
            "upsellpack" or "upsell" or "pack" => OpportunityType.UpsellPack,
            "creditavailable" or "credit" => OpportunityType.CreditAvailable,
            "newarrival" or "arrival" => OpportunityType.NewArrival,
            _ => Result.Failure<OpportunityType>(SalesAiErrors.Invalid)
        };
    }

    public static async Task<Result> EnsureProductOrderableAsync(
        ISalesDecisionCommandRepository decisions,
        IUnitOfWork unitOfWork,
        ICatalogProductClient catalog,
        Guid customerId,
        Guid? productId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (productId is not Guid id || id == Guid.Empty)
        {
            return Result.Success();
        }

        IReadOnlySet<Guid> existing = await catalog.FindExistingProductIdsAsync([id], cancellationToken);
        if (existing.Contains(id))
        {
            return Result.Success();
        }

        decisions.Add(SalesDecision.Record(
            SalesDecisionKind.Opportunity,
            customerId,
            id,
            SalesDecisionOutcome.Blocked,
            "policy-blocked: product is not orderable",
            now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Failure(SalesAiErrors.ProductNotOrderable);
    }
}
