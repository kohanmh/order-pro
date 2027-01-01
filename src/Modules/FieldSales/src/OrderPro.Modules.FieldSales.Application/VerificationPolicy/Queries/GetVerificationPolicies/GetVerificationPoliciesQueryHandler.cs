using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

internal sealed class GetVerificationPoliciesQueryHandler(IVerificationPolicyQueryRepository queries)
    : IQueryHandler<GetVerificationPoliciesQuery, IReadOnlyList<VisitVerificationPolicyResponse>>
{
    public async Task<Result<IReadOnlyList<VisitVerificationPolicyResponse>>> Handle(
        GetVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        List<VerificationPolicyMapper.PolicyRow> rows = await queries.GetVerificationPoliciesAsync(search, request.IsDefault, request.Mode, cancellationToken);
        return rows.Select(row => VerificationPolicyMapper.Map(row)).ToList();
    }
}
