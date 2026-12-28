namespace OrderPro.Modules.Assistant.Application.Assistant;

internal sealed record AssistantSubstituteSource(
    string Name,
    string? Brand,
    int? PiecesPerCarton,
    decimal? Price);

internal sealed record AssistantSubstituteCandidate(
    Guid ProductId,
    string Name,
    string? Brand,
    int? PiecesPerCarton,
    decimal? Price,
    bool DiscountConfirmed);

/// <summary>
/// Orders already-purchasable substitutes. Buyability is applied by the caller before this ranker.
/// Priority: same product different pack, same brand, similar other brand, price band, confirmed discount.
/// </summary>
internal static class AssistantSubstituteRanker
{
    internal const string SameProductDifferentPack = "same_product_different_pack";
    internal const string SameBrandCategory = "same_brand_category";
    internal const string OtherBrandSimilar = "other_brand_similar";
    internal const string PriceBand = "price_band";
    internal const string DiscountedSubstitute = "discounted_substitute";
    internal const string Other = "alternate_available";

    internal static IReadOnlyList<(AssistantSubstituteCandidate Candidate, string Kind)> Rank(
        AssistantSubstituteSource source,
        IEnumerable<AssistantSubstituteCandidate> candidates)
    {
        return
        [
            .. candidates
                .Select(candidate => (Candidate: candidate, Kind: KindFor(source, candidate)))
                .OrderBy(item => Tier(item.Kind))
                .ThenByDescending(item => item.Candidate.DiscountConfirmed)
                .ThenBy(item => item.Candidate.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Candidate.ProductId)
        ];
    }

    private static string KindFor(AssistantSubstituteSource source, AssistantSubstituteCandidate candidate)
    {
        bool sourceSolid = source.Name.Contains("جامد", StringComparison.Ordinal);
        bool candidateLiquid = candidate.Name.Contains("مایع", StringComparison.Ordinal)
            || candidate.Name.Contains("مايع", StringComparison.Ordinal);
        if (sourceSolid && candidateLiquid)
        {
            return Other;
        }

        bool sameBrand = SameText(source.Brand, candidate.Brand);
        bool differentPack = source.PiecesPerCarton is > 0
            && candidate.PiecesPerCarton is > 0
            && source.PiecesPerCarton != candidate.PiecesPerCarton;
        if (sameBrand && differentPack && SharesToken(source.Name, candidate.Name))
        {
            return SameProductDifferentPack;
        }

        if (sameBrand)
        {
            return SameBrandCategory;
        }

        if (SharesToken(source.Name, candidate.Name))
        {
            return OtherBrandSimilar;
        }

        if (InPriceBand(source.Price, candidate.Price))
        {
            return PriceBand;
        }

        if (candidate.DiscountConfirmed)
        {
            return DiscountedSubstitute;
        }

        return Other;
    }

    private static int Tier(string kind) => kind switch
    {
        SameProductDifferentPack => 0,
        SameBrandCategory => 1,
        OtherBrandSimilar => 2,
        PriceBand => 3,
        DiscountedSubstitute => 4,
        _ => 5
    };

    private static bool InPriceBand(decimal? sourcePrice, decimal? candidatePrice)
    {
        if (sourcePrice is not > 0 || candidatePrice is not > 0)
        {
            return false;
        }

        decimal ratio = candidatePrice.Value / sourcePrice.Value;
        return ratio is >= 0.75m and <= 1.25m;
    }

    private static bool SameText(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SharesToken(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        HashSet<string> tokens = new(StringComparer.OrdinalIgnoreCase);
        foreach (string token in Split(left))
        {
            tokens.Add(token);
        }

        foreach (string token in Split(right))
        {
            if (tokens.Contains(token))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> Split(string text)
    {
        foreach (string token in text.Split(
                     [' ', '\t', '-', '،', ',', '‌'],
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Length >= 3)
            {
                yield return token;
            }
        }
    }
}
