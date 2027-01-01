using OrderPro.Modules.FieldSales.Application.Verification;
namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

public sealed record GetVerificationPoliciesQuery(string SearchTerm = "", bool? IsDefault = null, string? Mode = null) : IQuery<IReadOnlyList<VisitVerificationPolicyResponse>>;
