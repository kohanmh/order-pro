using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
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

    public static async Task<Result> EnsureProductExistsAsync(
        ISalesDecisionCommandRepository decisions,
        IUnitOfWork unitOfWork,
        ICatalogQueryApi catalog,
        Guid customerId,
        Guid? productId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (productId is not Guid id || id == Guid.Empty)
        {
            return Result.Success();
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> lookup =
            await catalog.LookupProductsResultAsync([id], cancellationToken);
        if (lookup.IsFailure)
        {
            decisions.Add(SalesDecision.Record(
                SalesDecisionKind.Opportunity,
                customerId,
                id,
                SalesDecisionOutcome.Blocked,
                "catalog-lookup-unknown: product existence was not confirmed",
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(SalesAiErrors.ProductLookupUnknown);
        }

        if (lookup.Value.Any(item => item.Id == id))
        {
            return Result.Success();
        }

        decisions.Add(SalesDecision.Record(
            SalesDecisionKind.Opportunity,
            customerId,
            id,
            SalesDecisionOutcome.Blocked,
            "catalog-missing: product is not in catalog",
            now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Failure(SalesAiErrors.ProductNotInCatalog);
    }
}