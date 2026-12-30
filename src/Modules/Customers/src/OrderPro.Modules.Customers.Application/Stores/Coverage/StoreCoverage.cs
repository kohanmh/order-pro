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

    private static readonly JsonSerializerOptions RegistrationJson = new()
    {
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    public static bool IsValidRegistration(IReadOnlyList<PricingCoverageMatch> matches) =>
        matches.All(match => match is { VendorId: var vendorId, CandidateCount: >= 0 }
            && vendorId != Guid.Empty && !string.IsNullOrWhiteSpace(match.VendorName)
            && (match.CandidateCount != 1 || TrySelectBranch(match, out _)));

    // An empty array is a valid result. Missing or corrupt evidence cannot authorize replay.
    public static PricingCoverageMatch[]? ReadRegistration(string? snapshot)
    {
        PricingCoverageMatch[]? matches = Deserialize(snapshot, RegistrationJson);
        return matches is not null && IsValidRegistration(matches) ? matches : null;
    }

    private static PricingCoverageMatch[]? Deserialize(string? snapshot, JsonSerializerOptions? options)
    {
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot, options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static IReadOnlyList<StoreCoverageOutcome> Read(string? snapshot)
    {
        PricingCoverageMatch[]? matches = Deserialize(snapshot, null);
        if (matches is null || matches.Any(match => match is null))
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
}
