namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;

public sealed record SearchVerificationPoliciesResponse(
    IReadOnlyList<SearchVerificationPolicyResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchVerificationPolicyResponse(
    Guid Id,
    string Name);
