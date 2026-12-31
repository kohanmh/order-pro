using OrderPro.Modules.FieldSales.Application.Verification;
namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

public sealed record GetVerificationPoliciesQuery(string SearchTerm = "") : IQuery<IReadOnlyList<VisitVerificationPolicyResponse>>;
