using System.Globalization;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

internal sealed record BranchCustomerStatus(int CompanyId, string? StatusId);

internal sealed class StoreBranchStatusRow
{
    public Guid Id { get; init; }
    public Guid StoreId { get; init; }
    public Guid VendorId { get; init; }
    public Guid VendorBranchId { get; init; }
    public string? NationalCode { get; init; }
    public string? TagCode { get; init; }
    public string? PostalCode { get; init; }
    public int? OwnerCompanyId { get; init; }
    public string? OwnerStatus { get; init; }

    internal static int? CompanyCode(string? code) =>
        int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0
            ? value
            : null;

    // Expand the input only so SQL can seek on the NationalCode index.
    internal string[] NationalCodeVariants()
    {
        string? value = NationalCode?.Trim();
        if (value is not { Length: >= 8 and <= 11 } || !value.All(char.IsAsciiDigit) || value.All(ch => ch == '0'))
        {
            return [];
        }

        // Legal entity identifiers must not collide with personal identifiers.
        if (value.Length == 11)
        {
            return [value];
        }

        string digits = value.TrimStart('0');
        int minLength = Math.Max(8, digits.Length);
        return [.. Enumerable.Range(minLength, 11 - minLength).Select(length => digits.PadLeft(length, '0'))];
    }

    internal static Dictionary<int, string?> UniqueStatuses(IEnumerable<BranchCustomerStatus> matches) =>
        matches.GroupBy(match => match.CompanyId)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().StatusId);

    internal string Resolve(
        VendorBranchLookup? branch,
        IReadOnlySet<int?> ambiguousCodes,
        IReadOnlyDictionary<int, string?> statuses)
    {
        if (branch is null || branch.Id != VendorBranchId || branch.VendorId != VendorId ||
            CompanyCode(branch.Code) is not int code || ambiguousCodes.Contains(code))
        {
            return "unknown";
        }

        // The store's customer FK is authoritative only for its own branch.
        string? status = OwnerCompanyId == code ? OwnerStatus : statuses.GetValueOrDefault(code);
        return status switch
        {
            "1.101" => "active",
            "2.101" => "inactive",
            _ => "unknown"
        };
    }
}
