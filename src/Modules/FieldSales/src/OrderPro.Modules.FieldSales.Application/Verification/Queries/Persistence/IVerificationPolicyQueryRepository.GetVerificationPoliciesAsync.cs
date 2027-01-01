using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Verification;

using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;

internal partial interface IVerificationPolicyQueryRepository : IQueryRepository
{
    Task<List<VerificationPolicyMapper.PolicyRow>> GetVerificationPoliciesAsync(string? search, bool? isDefault, string? mode, CancellationToken cancellationToken);
}
