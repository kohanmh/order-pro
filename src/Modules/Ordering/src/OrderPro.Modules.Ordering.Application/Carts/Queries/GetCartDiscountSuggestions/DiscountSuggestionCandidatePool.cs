using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Builds the new-product candidate pool with cart-related scheme products first,
/// then independent high-discount products from the ranked page.
/// </summary>
internal static class DiscountSuggestionCandidatePool
{
    public const int RelatedSafetyCap = 300;
    public const int IndependentPageCap = 100;

    public static Guid[] Build(
        DiscountProductCandidates candidates,
        IReadOnlySet<Guid> existingProductIds,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        var related = new List<Guid>();
        var seen = new HashSet<Guid>(existingProductIds);

        void Consider(Guid productId)
        {
            if (productId == Guid.Empty
                || !seen.Add(productId)
                || allowedProductIds is not null && !allowedProductIds.Contains(productId))
            {
                return;
            }

            related.Add(productId);
        }

        foreach (DiscountComboCandidate combo in candidates.ComboCandidates)
        {
            bool touchesCart = combo.Products.Any(product => existingProductIds.Contains(product.ProductId));
            if (!touchesCart)
            {
                continue;
            }

            foreach (DiscountComboProductRequirement product in combo.Products)
            {
                Consider(product.ProductId);
            }
        }

        foreach (DiscountCartonVolumeCandidate scheme in candidates.EffectiveCartonVolumeCandidates
                     .Concat(candidates.EffectivePieceVolumeCandidates)
                     .Concat(candidates.EffectiveRialVolumeCandidates))
        {
            if (scheme.ProductIds.Count == 0)
            {
                continue;
            }

            bool touchesCart = scheme.ProductIds.Any(existingProductIds.Contains);
            if (!touchesCart)
            {
                continue;
            }

            foreach (Guid productId in scheme.ProductIds)
            {
                Consider(productId);
            }
        }

        Guid[] relatedCapped = [.. related.Take(RelatedSafetyCap)];
        HashSet<Guid> relatedSet = relatedCapped.ToHashSet();
        var independent = new List<Guid>();
        foreach (Guid productId in candidates.ProductIds)
        {
            if (productId == Guid.Empty
                || existingProductIds.Contains(productId)
                || relatedSet.Contains(productId)
                || allowedProductIds is not null && !allowedProductIds.Contains(productId))
            {
                continue;
            }

            independent.Add(productId);
        }

        return [.. relatedCapped, .. independent];
    }

    public static Guid[] CapOrderableIndependent(
        IReadOnlyList<Guid> orderableProductIds,
        IReadOnlySet<Guid> relatedProductIds,
        int independentCap = IndependentPageCap)
    {
        var kept = new List<Guid>();
        int independentKept = 0;
        foreach (Guid productId in orderableProductIds)
        {
            if (relatedProductIds.Contains(productId))
            {
                kept.Add(productId);
                continue;
            }

            if (independentKept >= independentCap)
            {
                continue;
            }

            kept.Add(productId);
            independentKept++;
        }

        return [.. kept];
    }
}
