using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;

public sealed record SearchVerificationPoliciesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchVerificationPoliciesResponse>;
