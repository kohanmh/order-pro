using System.Text.Json;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Coverage;

internal static class StoreCoverage
{
    public const string Matched = "matched";
    public const string Uncovered = "uncovered";
    public const string Ambiguous = "ambiguous";

    public static bool TrySelectBranch(PricingCoverageMatch match, out Guid branchId)
    {
        if (match.CandidateCount == 1 && match.BranchId is Guid id && id != Guid.Empty)
        {
            branchId = id;
            return true;
        }

        branchId = Guid.Empty;
        return false;
    }

    public static string Status(PricingCoverageMatch match)
    {
        if (TrySelectBranch(match, out _))
        {
            return Matched;
        }

        return match.CandidateCount == 0 ? Uncovered : Ambiguous;
    }

    public static IReadOnlyList<StoreCoverageOutcome> Read(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            return [];
        }

        try
        {
            PricingCoverageMatch[]? matches = JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot);
            if (matches is null)
            {
                return [];
            }

            return matches.Select(match =>
            {
                bool selected = TrySelectBranch(match, out Guid branchId);
                return new StoreCoverageOutcome(
                    match.VendorId,
                    match.VendorName,
                    Status(match),
                    selected ? branchId : null,
                    selected ? match.BranchName : null);
            }).ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
